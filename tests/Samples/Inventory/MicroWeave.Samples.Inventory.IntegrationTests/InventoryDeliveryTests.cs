using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MassTransit;
using MicroWeave.Samples.Contracts.Inventory.V1;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Testing;
using Npgsql;
using RabbitMQ.Client;

namespace MicroWeave.Samples.Inventory.IntegrationTests;

public sealed class InventoryDeliveryTests(InventoryApiFixture fixture) : IClassFixture<InventoryApiFixture>
{
    private const string QueueName = "inventory-reserve-v1";

    [Fact]
    public async Task SameMessageIsDeduplicatedAndNewMessageCannotReserveTwice()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        var cancellationToken = deadline.Token;
        await using var events = new BrokerProbe<InventoryReservationEvaluatedV1>(fixture.BrokerConnectionString);
        await events.StartAsync(cancellationToken);
        var product = await RegisterStockAsync(cancellationToken);
        var order = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        var command = new ReserveInventoryV1(order, [new InventoryLineV1(product, 2)]);

        await events.SendAsync(QueueName, command, messageId, correlationId, cancellationToken);
        var first = await events.ReceiveAsync(cancellationToken);
        first.Should().Be((new InventoryReservationEvaluatedV1(order, true, null), correlationId));

        // A changed replay would emit a conflict if it reached the handler.
        await events.SendAsync(QueueName, command with { Lines = [new InventoryLineV1(product, 3)] },
            messageId, correlationId, cancellationToken);
        await events.SendAsync(QueueName, command, Guid.NewGuid(), correlationId, cancellationToken);
        var businessReplay = await events.ReceiveAsync(cancellationToken);
        businessReplay.Should().Be(first);

        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var inbox = new NpgsqlCommand("""SELECT "ReceiveCount" FROM "InboxState" WHERE "MessageId" = $1""", database);
        inbox.Parameters.Add(new NpgsqlParameter { Value = messageId });
        using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        while ((int)(await inbox.ExecuteScalarAsync(cancellationToken))! < 2)
        {
            await poll.WaitForNextTickAsync(cancellationToken);
        }

        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        quiet.CancelAfter(TimeSpan.FromSeconds(1));
        var unexpected = async () => await events.ReceiveAsync(quiet.Token);
        await unexpected.Should().ThrowAsync<OperationCanceledException>();
        (await ReadStockAsync(product, cancellationToken)).ReservedQuantity.Should().Be(2);
    }

    [Fact]
    public async Task FailingToPersistTheConsumerOutboxRollsBackStockAndFaultsTheCommand()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        var cancellationToken = deadline.Token;
        var product = await RegisterStockAsync(cancellationToken);
        var order = Guid.NewGuid();
        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var blockOutbox = new NpgsqlCommand(
            """ALTER TABLE "OutboxMessage" ADD CONSTRAINT test_outbox_failure CHECK (false) NOT VALID""", database);
        await blockOutbox.ExecuteNonQueryAsync(cancellationToken);

        try
        {
            await using var faults = new BrokerProbe<Fault<ReserveInventoryV1>>(fixture.BrokerConnectionString);
            await faults.StartAsync(cancellationToken);
            var messageId = Guid.NewGuid();
            await faults.SendAsync(QueueName, new ReserveInventoryV1(order, [new InventoryLineV1(product, 2)]),
                messageId, order, cancellationToken);

            var (fault, _) = await faults.ReceiveAsync(cancellationToken);
            fault.FaultedMessageId.Should().Be(messageId);
            (await ReadStockAsync(product, cancellationToken)).ReservedQuantity.Should().Be(0);
            await using var reservation = new NpgsqlCommand("SELECT count(*) FROM inventory_reservations WHERE order_id = $1", database);
            reservation.Parameters.Add(new NpgsqlParameter { Value = order });
            (await reservation.ExecuteScalarAsync(cancellationToken)).Should().Be(0L);

            var connectionFactory = new ConnectionFactory { Uri = new Uri(fixture.BrokerConnectionString) };
            await using var broker = await connectionFactory.CreateConnectionAsync(cancellationToken);
            await using var channel = await broker.CreateChannelAsync(cancellationToken: cancellationToken);
            using var poll = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
            while ((await channel.QueueDeclareAsync(QueueName + "_error", durable: true, exclusive: false,
                autoDelete: false, cancellationToken: cancellationToken)).MessageCount == 0)
            {
                await poll.WaitForNextTickAsync(cancellationToken);
            }
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await using var unblockOutbox = new NpgsqlCommand(
                """ALTER TABLE "OutboxMessage" DROP CONSTRAINT test_outbox_failure""", database);
            await unblockOutbox.ExecuteNonQueryAsync(cleanup.Token);
        }
    }

    [Fact]
    public async Task TransientDatabaseFailuresRetryAndApplyTheReservationOnce()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(75));
        var cancellationToken = deadline.Token;
        var product = await RegisterStockAsync(cancellationToken);
        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var install = new NpgsqlCommand("""
            CREATE SEQUENCE delivery_attempts;
            CREATE FUNCTION test_reservation_retry() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('delivery_attempts') <= 2 THEN
                    RAISE EXCEPTION 'Injected transient failure' USING ERRCODE = '40001';
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER test_reservation_retry BEFORE INSERT ON inventory_reservations
                FOR EACH ROW EXECUTE FUNCTION test_reservation_retry();
            """, database);
        await install.ExecuteNonQueryAsync(cancellationToken);

        try
        {
            await using var events = new BrokerProbe<InventoryReservationEvaluatedV1>(fixture.BrokerConnectionString);
            await events.StartAsync(cancellationToken);
            var order = Guid.NewGuid();
            await events.SendAsync(QueueName, new ReserveInventoryV1(order, [new InventoryLineV1(product, 2)]),
                Guid.NewGuid(), order, cancellationToken);
            var (message, _) = await events.ReceiveAsync(cancellationToken);

            message.Should().Be(new InventoryReservationEvaluatedV1(order, true, null));
            (await ReadStockAsync(product, cancellationToken)).ReservedQuantity.Should().Be(2);
            await using var attempts = new NpgsqlCommand("SELECT last_value FROM delivery_attempts", database);
            (await attempts.ExecuteScalarAsync(cancellationToken)).Should().Be(3L);
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await using var uninstall = new NpgsqlCommand("""
                DROP TRIGGER test_reservation_retry ON inventory_reservations;
                DROP FUNCTION test_reservation_retry();
                DROP SEQUENCE delivery_attempts;
                """, database);
            await uninstall.ExecuteNonQueryAsync(cleanup.Token);
        }
    }

    private async Task<Guid> RegisterStockAsync(CancellationToken cancellationToken)
    {
        var product = Guid.NewGuid();
        using var registered = await fixture.Client.PutAsJsonAsync(
            $"/api/inventory/stock/{product}", new { Quantity = 5 }, cancellationToken);
        registered.StatusCode.Should().Be(HttpStatusCode.NoContent);
        return product;
    }

    private async Task<GetStockResponse> ReadStockAsync(Guid product, CancellationToken cancellationToken) =>
        (await fixture.Client.GetFromJsonAsync<GetStockResponse>($"/api/inventory/stock/{product}", cancellationToken))!;
}
