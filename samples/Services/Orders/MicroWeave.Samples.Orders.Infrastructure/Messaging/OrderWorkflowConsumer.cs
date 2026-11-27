using MassTransit;
using MicroWeave.Samples.Contracts.Inventory.V1;
using MicroWeave.Samples.Contracts.Orders.V1;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Orders.Infrastructure.Workflows;

namespace MicroWeave.Samples.Orders.Infrastructure.Messaging;

internal sealed class OrderWorkflowConsumer(OrderWorkflowCoordinator coordinator) :
    IConsumer<OrderCreatedV1>,
    IConsumer<OrderCancellationRequestedV1>,
    IConsumer<InventoryReservationEvaluatedV1>,
    IConsumer<PaymentProcessingEvaluatedV1>,
    IConsumer<InventoryReleaseEvaluatedV1>,
    IConsumer<PaymentCompensationEvaluatedV1>
{
    public Task Consume(ConsumeContext<OrderCreatedV1> context) =>
        AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.Created);

    public Task Consume(ConsumeContext<OrderCancellationRequestedV1> context) =>
        AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.CancellationRequested);

    public Task Consume(ConsumeContext<InventoryReservationEvaluatedV1> context) =>
        context.Message is { Reserved: true } or { ErrorCode: "inventory.stock.insufficient" or "inventory.stock.not_found" }
            ? AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.InventoryEvaluated, context.Message.Reserved)
            : Task.CompletedTask;

    public Task Consume(ConsumeContext<PaymentProcessingEvaluatedV1> context) =>
        context.Message is { Charged: true } or { ErrorCode: "payments.declined" }
            ? AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.PaymentEvaluated, context.Message.Charged)
            : Task.CompletedTask;

    public Task Consume(ConsumeContext<InventoryReleaseEvaluatedV1> context) =>
        AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.InventoryReleaseEvaluated, context.Message.Released);

    public Task Consume(ConsumeContext<PaymentCompensationEvaluatedV1> context) =>
        AdvanceAsync(context, context.Message.OrderId, OrderWorkflowSignal.PaymentCompensationEvaluated, context.Message.Compensated);

    private Task AdvanceAsync(ConsumeContext context, Guid id, OrderWorkflowSignal signal, bool succeeded = true) =>
        coordinator.AdvanceAsync(id, signal, succeeded, context, context.CancellationToken);
}
