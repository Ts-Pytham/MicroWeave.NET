using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Domain;
using Npgsql;

namespace MicroWeave.Samples.AppHost.IntegrationTests;

public sealed partial class AppHostTests
{
    private static async Task VerifyDistributedWorkflowAsync(DistributedApplication app, CancellationToken cancellationToken)
    {
        using var orders = app.CreateHttpClient("gateway");
        using var inventory = app.CreateHttpClient("gateway");
        using var payments = app.CreateHttpClient("gateway");
        var productId = Guid.NewGuid();
        using var stock = await inventory.PutAsJsonAsync($"/api/inventory/stock/{productId}", new { Quantity = 8 }, cancellationToken);
        stock.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var (approved, transient, declined, unavailable) = (
            await CreateAsync(productId, 10m, replay: true), await CreateAsync(productId, 17m),
            await CreateAsync(productId, 13m), await CreateAsync(Guid.NewGuid(), 10m));

        await WaitForOrderAsync(orders, approved, OrderStatus.Confirmed, cancellationToken);
        await WaitForOrderAsync(orders, transient, OrderStatus.Confirmed, cancellationToken);
        var rejected = await WaitForOrderAsync(orders, declined, OrderStatus.Rejected, cancellationToken);
        rejected.RejectionReason.Should().Be(OrderRejectionReason.PaymentDeclined);
        var outOfStock = await WaitForOrderAsync(orders, unavailable, OrderStatus.Rejected, cancellationToken);
        outOfStock.RejectionReason.Should().Be(OrderRejectionReason.InventoryUnavailable);
        using var missingPayment = await payments.GetAsync($"/api/payments/{unavailable}", cancellationToken);
        missingPayment.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReadPaymentAsync(declined)).Status.Should().Be(PaymentStatus.Declined);
        (await ReadPaymentAsync(transient)).ChargeReference.Should().Be($"sim-charge-{transient:N}");
        (await ReadStockAsync()).ReservedQuantity.Should().Be(2);

        var cancelled = await CreateAsync(productId, 19m);
        await WaitForOrderAsync(orders, cancelled, OrderStatus.PaymentPending, cancellationToken);
        using var cancel = await orders.PostAsync($"/api/orders/{cancelled}/cancellation", null, cancellationToken);
        cancel.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await WaitForOrderAsync(orders, cancelled, OrderStatus.Cancelled, cancellationToken);
        var compensated = await ReadPaymentAsync(cancelled);
        compensated.Status.Should().BeOneOf(PaymentStatus.Cancelled, PaymentStatus.Refunded);
        (await ReadStockAsync()).ReservedQuantity.Should().Be(2);

        var timedOut = await CreateAsync(productId, 23m);
        await WaitForOrderAsync(orders, timedOut, OrderStatus.PaymentPending, cancellationToken);
        await StopAsync("orders");
        await WaitForPersistedDeadlineAsync(app, timedOut, cancellationToken);
        await StartAsync("orders");
        using var restarted = app.CreateHttpClient("gateway");
        var recovered = await WaitForOrderAsync(restarted, timedOut, OrderStatus.Cancelled, cancellationToken);
        recovered.RequiresInventoryRelease.Should().BeFalse();
        recovered.RequiresPaymentCompensation.Should().BeFalse();
        var refunded = await ReadPaymentAsync(timedOut);
        refunded.Status.Should().Be(PaymentStatus.Refunded);
        refunded.RefundReference.Should().Be($"sim-refund-{timedOut:N}");
        (await ReadStockAsync()).ReservedQuantity.Should().Be(2);

        await StopAsync("inventory");
        await StopAsync("inventory-replica");
        var interrupted = await CreateAsync(productId, 10m, restarted);
        var pending = await WaitForOrderAsync(restarted, interrupted, OrderStatus.CancellationPending, cancellationToken);
        pending.RequiresInventoryRelease.Should().BeTrue();
        await WaitForCompensationRetryAsync(app, interrupted, cancellationToken);
        await StartAsync("inventory");
        await StartAsync("inventory-replica");
        await WaitForOrderAsync(restarted, interrupted, OrderStatus.Cancelled, cancellationToken);
        using var restartedInventory = app.CreateHttpClient("gateway");
        var finalStock = await restartedInventory.GetFromJsonAsync<GetStockResponse>(
            $"/api/inventory/stock/{productId}", cancellationToken);
        finalStock!.ReservedQuantity.Should().Be(2);

        async Task<Guid> CreateAsync(Guid product, decimal amount, HttpClient? client = null, bool replay = false)
        {
            var body = new
            {
                CustomerId = Guid.NewGuid(),
                Currency = "USD",
                Lines = new[] { new { ProductId = product, Quantity = 1, UnitPrice = amount } }
            };
            var key = Guid.NewGuid().ToString("N");
            using var request = CreateRequest();
            using var response = await (client ?? orders).SendAsync(request, cancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            if (replay)
            {
                using var repeatedRequest = CreateRequest();
                using var repeatedResponse = await (client ?? orders).SendAsync(repeatedRequest, cancellationToken);
                repeatedResponse.StatusCode.Should().Be(HttpStatusCode.Created);
                repeatedResponse.Headers.Location.Should().Be(response.Headers.Location);
            }

            return Guid.Parse(response.Headers.Location!.OriginalString.Split('/')[^1]);

            HttpRequestMessage CreateRequest()
            {
                var message = new HttpRequestMessage(HttpMethod.Post, "/api/orders") { Content = JsonContent.Create(body) };
                message.Headers.Add("Idempotency-Key", key);
                return message;
            }
        }

        async Task<GetPaymentResponse> ReadPaymentAsync(Guid id) =>
            (await payments.GetFromJsonAsync<GetPaymentResponse>($"/api/payments/{id}", cancellationToken))!;

        async Task<GetStockResponse> ReadStockAsync() =>
            (await inventory.GetFromJsonAsync<GetStockResponse>($"/api/inventory/stock/{productId}", cancellationToken))!;

        async Task StopAsync(string service)
        {
            var commands = app.Services.GetRequiredService<ResourceCommandService>();
            var stopped = await commands.ExecuteCommandAsync(service, KnownResourceCommands.StopCommand, cancellationToken);
            stopped.Success.Should().BeTrue("{0}", stopped.Message);
            await app.ResourceNotifications.WaitForResourceAsync(service,
                [KnownResourceStates.Exited, KnownResourceStates.Finished], cancellationToken);
        }

        async Task StartAsync(string service)
        {
            var commands = app.Services.GetRequiredService<ResourceCommandService>();
            var started = await commands.ExecuteCommandAsync(service, KnownResourceCommands.StartCommand, cancellationToken);
            started.Success.Should().BeTrue("{0}", started.Message);
            await app.ResourceNotifications.WaitForResourceHealthyAsync(service, cancellationToken);
        }
    }

    private static async Task WaitForPersistedDeadlineAsync(DistributedApplication app, Guid orderId,
        CancellationToken cancellationToken)
    {
        var connection = await app.GetConnectionStringAsync("orders-db", cancellationToken);
        await using var database = new NpgsqlConnection(connection);
        await database.OpenAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT next_action_utc - clock_timestamp() FROM order_workflows WHERE order_id = $1 AND timed_out_utc IS NULL", database);
        read.Parameters.Add(new NpgsqlParameter { Value = orderId });
        var value = await read.ExecuteScalarAsync(cancellationToken);
        var remaining = value.Should().BeOfType<TimeSpan>("order {0} should retain an unprocessed payment deadline", orderId).Which;
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(remaining, cancellationToken);
        }
    }

    private static async Task WaitForCompensationRetryAsync(DistributedApplication app, Guid orderId,
        CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        var connection = await app.GetConnectionStringAsync("orders-db", token);
        await using var database = new NpgsqlConnection(connection);
        await database.OpenAsync(token);
        await using var read = new NpgsqlCommand(
            "SELECT compensation_attempts FROM order_workflows WHERE order_id = $1 AND timed_out_utc IS NOT NULL", database);
        read.Parameters.Add(new NpgsqlParameter { Value = orderId });
        using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        while (await read.ExecuteScalarAsync(token) is not (int and >= 2))
        {
            await poll.WaitForNextTickAsync(token);
        }
    }

    private static async Task<GetOrderResponse> WaitForOrderAsync(
        HttpClient orders, Guid id, OrderStatus expected, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        deadline.CancelAfter(TimeSpan.FromSeconds(50));
        GetOrderResponse? order = null;
        try
        {
            do
            {
                order = await orders.GetFromJsonAsync<GetOrderResponse>($"/api/orders/{id}", deadline.Token);
                if (order?.Status == expected ||
                    (order?.Status is OrderStatus.Confirmed or OrderStatus.Cancelled or OrderStatus.Rejected))
                {
                    break;
                }
            }
            while (await poll.WaitForNextTickAsync(deadline.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }

        order.Should().NotBeNull();
        order!.Status.Should().Be(expected, "order {0} should reach the expected workflow state", id);
        return order;
    }
}
