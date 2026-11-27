using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Contracts;
using MicroWeave.Samples.Contracts.Inventory.V1;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;

namespace MicroWeave.Samples.Orders.Infrastructure.Workflows;

internal sealed class OrderWorkflowCoordinator(
    OrdersDbContext database, TimeProvider clock, IOptions<OrderWorkflowOptions> options,
    ILogger<OrderWorkflowCoordinator> logger)
{
    private const int MaxCompensationAttempts = 5;

    public async Task AdvanceAsync(
        Guid id,
        OrderWorkflowSignal signal,
        bool succeeded,
        ISendEndpointProvider sender,
        CancellationToken cancellationToken)
    {
        // All workflow deliveries for this order serialize on its aggregate row.
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM orders WHERE id = {id} FOR UPDATE", cancellationToken);
        var order = await database.Orders.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (order is null || order.Status is OrderStatus.Confirmed or OrderStatus.Cancelled or OrderStatus.Rejected)
        {
            return;
        }

        var workflow = await database.Workflows.SingleOrDefaultAsync(candidate => candidate.OrderId == id, cancellationToken);
        if (workflow is null)
        {
            if (signal is not (OrderWorkflowSignal.Created or OrderWorkflowSignal.CancellationRequested))
            {
                return;
            }

            workflow = new OrderWorkflow { OrderId = id };
            database.Workflows.Add(workflow);
            if (order.Status == OrderStatus.Pending)
            {
                await SendAsync(sender, WorkflowQueues.ReserveInventory,
                    new ReserveInventoryV1(id, order.Items.Select(item => new InventoryLineV1(item.ProductId, item.Quantity)).ToArray()),
                    id, cancellationToken);
                workflow.NextActionUtc = clock.GetUtcNow() + options.Value.StepTimeout;
                return;
            }
        }

        if (order.Status == OrderStatus.CancellationPending && !workflow.CancellationStarted)
        {
            workflow.CancellationStarted = true;
            await DispatchCompensationsAsync(order, workflow, sender, cancellationToken);
            return;
        }

        if (signal is OrderWorkflowSignal.InventoryEvaluated or OrderWorkflowSignal.PaymentEvaluated &&
            workflow.NextActionUtc <= clock.GetUtcNow() &&
            order.Status is OrderStatus.Pending or OrderStatus.PaymentPending)
        {
            signal = OrderWorkflowSignal.DeadlineElapsed;
        }

        switch (signal)
        {
            case OrderWorkflowSignal.InventoryEvaluated when order.Status == OrderStatus.Pending:
                if (succeeded)
                {
                    RequireSuccess(order.MarkInventoryReserved());
                    RequireSuccess(order.MarkPaymentPending());
                    await SendAsync(sender, WorkflowQueues.ProcessPayment,
                        new ProcessPaymentV1(id, order.Total.Amount, order.Total.Currency), id, cancellationToken);
                    workflow.NextActionUtc = clock.GetUtcNow() + options.Value.StepTimeout;
                }
                else
                {
                    RequireSuccess(order.RejectForUnavailableStock());
                    workflow.NextActionUtc = null;
                }
                break;

            case OrderWorkflowSignal.PaymentEvaluated when order.Status == OrderStatus.PaymentPending:
                if (succeeded)
                {
                    RequireSuccess(order.Confirm());
                    workflow.NextActionUtc = null;
                }
                else
                {
                    RequireSuccess(order.RejectForDeclinedPayment());
                    await DispatchCompensationsAsync(order, workflow, sender, cancellationToken);
                }
                break;

            case OrderWorkflowSignal.InventoryReleaseEvaluated when succeeded && order.RequiresInventoryRelease:
                RequireSuccess(order.ConfirmInventoryRelease());
                break;

            case OrderWorkflowSignal.PaymentCompensationEvaluated when succeeded && order.RequiresPaymentCompensation:
                RequireSuccess(order.ConfirmPaymentCompensation());
                break;

            case OrderWorkflowSignal.DeadlineElapsed when workflow.NextActionUtc <= clock.GetUtcNow():
                if (order.Status is OrderStatus.Pending or OrderStatus.InventoryReserved or OrderStatus.PaymentPending)
                {
                    logger.LogWarning("Order workflow deadline elapsed for {OrderId} in {OrderStatus}", id, order.Status);
                    workflow.TimedOutUtc = clock.GetUtcNow();
                    RequireSuccess(order.RequestCancellation());
                    workflow.CancellationStarted = true;
                }
                await DispatchCompensationsAsync(order, workflow, sender, cancellationToken);
                break;
        }

        if (order.Status is OrderStatus.Rejected or OrderStatus.Cancelled)
        {
            workflow.NextActionUtc = null;
        }
    }

    private async Task DispatchCompensationsAsync(Order order, OrderWorkflow workflow, ISendEndpointProvider sender,
        CancellationToken cancellationToken)
    {
        if (workflow.CompensationAttempts >= MaxCompensationAttempts)
        {
            workflow.NextActionUtc = null;
            logger.LogError("Order {OrderId} is still awaiting compensation after {Attempts} dispatches",
                order.Id, workflow.CompensationAttempts);
            return;
        }

        if (order.RequiresInventoryRelease)
        {
            await SendAsync(sender, WorkflowQueues.ReleaseInventory, new ReleaseInventoryV1(order.Id),
                order.Id, cancellationToken);
        }

        if (order.RequiresPaymentCompensation)
        {
            await SendAsync(sender, WorkflowQueues.CompensatePayment,
                new CompensatePaymentV1(order.Id, order.Total.Amount, order.Total.Currency), order.Id, cancellationToken);
        }

        workflow.CompensationAttempts++;
        workflow.NextActionUtc = clock.GetUtcNow() + options.Value.CompensationInterval;
    }

    private static async Task SendAsync<T>(ISendEndpointProvider sender, string queue, T command, Guid id,
        CancellationToken cancellationToken) where T : class
    {
        var endpoint = await sender.GetSendEndpoint(new Uri($"queue:{queue}"));
        await endpoint.Send(command, context => context.CorrelationId = id, cancellationToken);
    }

    private static void RequireSuccess(Result result)
    {
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException($"Unexpected workflow transition: {result.Error.Code}");
        }
    }
}
