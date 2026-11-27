using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MicroWeave.Samples.Contracts.Orders.V1;
using MicroWeave.Samples.Orders.Application.CreateOrder;
using MicroWeave.Samples.Testing;
using Npgsql;

namespace MicroWeave.Samples.Orders.IntegrationTests;

public sealed class OrderDeliveryTests(OrdersApiFixture fixture) : IClassFixture<OrdersApiFixture>
{
    [Fact]
    public async Task OrderAndOutboxCommitTogetherAndDeliverAfterTheBrokerAndApiRestart()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        var cancellationToken = deadline.Token;
        await fixture.StopBrokerAsync(cancellationToken);

        var requestKey = Guid.NewGuid().ToString("N");
        var productId = Guid.NewGuid();
        var body = new CreateOrderBody(Guid.NewGuid(), "USD", [new CreateOrderLine(productId, 2, 4m)]);
        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var blockOutbox = new NpgsqlCommand(
            """ALTER TABLE "OutboxMessage" ADD CONSTRAINT test_outbox_failure CHECK (false)""", database);
        await blockOutbox.ExecuteNonQueryAsync(cancellationToken);
        using (var failed = await CreateAsync())
        {
            failed.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        }

        (await CountAsync("orders")).Should().Be(0);
        (await CountAsync("order_requests")).Should().Be(0);
        (await CountAsync("\"OutboxMessage\"")).Should().Be(0);

        await using var unblockOutbox = new NpgsqlCommand(
            """ALTER TABLE "OutboxMessage" DROP CONSTRAINT test_outbox_failure""", database);
        await unblockOutbox.ExecuteNonQueryAsync(cancellationToken);
        using var creation = await CreateAsync();
        creation.StatusCode.Should().Be(HttpStatusCode.Created);
        var order = await creation.Content.ReadFromJsonAsync<OrderCreatedResponse>(cancellationToken);
        order.Should().NotBeNull();

        using var replay = await CreateAsync();
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        replay.Headers.Location.Should().Be(creation.Headers.Location);
        (await CountAsync("orders")).Should().Be(1);
        (await CountAsync("\"OutboxMessage\"")).Should().Be(1);

        await fixture.StopApiAsync();
        await fixture.StartBrokerAsync(cancellationToken);
        await using var events = new BrokerProbe<OrderCreatedV1>(fixture.BrokerConnectionString);
        await events.StartAsync(cancellationToken);
        fixture.StartApi();
        var (message, correlationId) = await events.ReceiveAsync(cancellationToken);
        correlationId.Should().Be(order!.Id);
        message.Should().BeEquivalentTo(new OrderCreatedV1(order.Id, 8m, "USD", [new OrderLineV1(productId, 2)]));

        async Task<HttpResponseMessage> CreateAsync()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders") { Content = JsonContent.Create(body) };
            request.Headers.Add("Idempotency-Key", requestKey);
            return await fixture.Client.SendAsync(request, cancellationToken);
        }

        async Task<long> CountAsync(string table)
        {
            await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", database);
            return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        }
    }
}
