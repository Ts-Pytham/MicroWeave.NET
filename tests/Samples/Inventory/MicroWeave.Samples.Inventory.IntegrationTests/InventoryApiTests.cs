using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MicroWeave.Samples.Inventory.Application;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Inventory.Application.ReserveInventory;
using MicroWeave.Samples.Inventory.Infrastructure;
using MicroWeave.Samples.Inventory.Infrastructure.Persistence;
using MicroWeave.Samples.Testing;
using Npgsql;

namespace MicroWeave.Samples.Inventory.IntegrationTests;

public sealed class InventoryApiFixture() : PostgreSqlApiFixture<InventoryDbContext>("Inventory");

public sealed class InventoryApiTests(InventoryApiFixture fixture) : IClassFixture<InventoryApiFixture>
{
    [Fact]
    public async Task Reserve_ConcurrentOrdersCannotOversellAndRejectionIsDurable()
    {
        var limited = await RegisterAsync(5);
        var other = await RegisterAsync(10);
        var orders = new[] { Guid.NewGuid(), Guid.NewGuid() };
        ReserveInventoryLine[] lines = [new(limited, 4), new(other, 3)];

        var responses = await Task.WhenAll(ReserveAsync(orders[0], lines), ReserveAsync(orders[1], [lines[1], lines[0]]));

        responses.Select(response => response.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.NoContent, HttpStatusCode.UnprocessableEntity]);
        var winner = Array.FindIndex(responses, response => response.IsSuccessStatusCode);
        (await StockAsync(limited)).AvailableQuantity.Should().Be(1);
        (await StockAsync(other)).ReservedQuantity.Should().Be(3);

        using var release = await ReleaseAsync(orders[winner]);
        release.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var replay = await ReserveAsync(orders[1 - winner], lines);
        replay.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await StockAsync(limited)).AvailableQuantity.Should().Be(5);
        (await StockAsync(other)).ReservedQuantity.Should().Be(0);
    }

    [Fact]
    public async Task Reserve_DuplicateReserveAndReleaseApplyTheirEffectsOnce()
    {
        var product = await RegisterAsync(5);
        var order = Guid.NewGuid();
        ReserveInventoryLine[] lines = [new(product, 2)];
        var responses = await Task.WhenAll(ReserveAsync(order, lines), ReserveAsync(order, lines));

        responses.Should().OnlyContain(response => response.StatusCode == HttpStatusCode.NoContent);
        (await StockAsync(product)).ReservedQuantity.Should().Be(2);

        using var changed = await ReserveAsync(order, [new(product, 3)]);
        changed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var first = await ReleaseAsync(order);
        using var second = await ReleaseAsync(order);
        first.StatusCode.Should().Be(HttpStatusCode.NoContent);
        second.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StockAsync(product)).AvailableQuantity.Should().Be(5);
    }

    [Fact]
    public async Task ReleaseBeforeReserve_BlocksLateReservation()
    {
        var product = await RegisterAsync(5);
        var order = Guid.NewGuid();

        using var release = await ReleaseAsync(order);
        release.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var reserve = await ReserveAsync(order, [new(product, 2)]);
        reserve.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await StockAsync(product)).ReservedQuantity.Should().Be(0);
    }

    [Fact]
    public async Task Reserve_WhenSavingTheReservationFailsRollsBackEveryStockChange()
    {
        var first = await RegisterAsync(5);
        var second = await RegisterAsync(5);
        var order = Guid.NewGuid();
        ReserveInventoryLine[] lines = [new(first, 2), new(second, 3)];

        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var addConstraint = new NpgsqlCommand(
            $"ALTER TABLE inventory_reservations ADD CONSTRAINT ck_test_fail_reservation CHECK (order_id <> '{order:D}')",
            database);
        await addConstraint.ExecuteNonQueryAsync(cancellationToken);
        try
        {
            using var failed = await ReserveAsync(order, lines);
            failed.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            (await StockAsync(first)).ReservedQuantity.Should().Be(0);
            (await StockAsync(second)).ReservedQuantity.Should().Be(0);
        }
        finally
        {
            await using var removeConstraint = new NpgsqlCommand(
                "ALTER TABLE inventory_reservations DROP CONSTRAINT ck_test_fail_reservation", database);
            using var cleanupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await removeConstraint.ExecuteNonQueryAsync(cleanupDeadline.Token);
        }

        using var retried = await ReserveAsync(order, lines);
        retried.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await StockAsync(first)).ReservedQuantity.Should().Be(2);
        (await StockAsync(second)).ReservedQuantity.Should().Be(3);
    }

    [Fact]
    public async Task Stock_EnforcesUniqueProductsAndDatabaseQuantityConstraint()
    {
        var product = await RegisterAsync(5);
        var cancellationToken = TestContext.Current.CancellationToken;
        using var duplicate = await fixture.Client.PutAsJsonAsync(
            $"/api/inventory/stock/{product}", new RegisterStockBody(4), cancellationToken);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "UPDATE product_stock SET reserved_quantity = 6 WHERE product_id = $1", database);
        command.Parameters.Add(new NpgsqlParameter { Value = product });

        var violation = await FluentActions.Awaiting(() => command.ExecuteNonQueryAsync(cancellationToken))
            .Should().ThrowExactlyAsync<PostgresException>();
        violation.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        (await StockAsync(product)).AvailableQuantity.Should().Be(5);
    }

    private async Task<Guid> RegisterAsync(int quantity)
    {
        var product = Guid.NewGuid();
        using var response = await fixture.Client.PutAsJsonAsync(
            $"/api/inventory/stock/{product}", new RegisterStockBody(quantity), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        return product;
    }

    private async Task<GetStockResponse> StockAsync(Guid product) =>
        (await fixture.Client.GetFromJsonAsync<GetStockResponse>($"/api/inventory/stock/{product}", TestContext.Current.CancellationToken))!;

    private Task<HttpResponseMessage> ReserveAsync(Guid order, ReserveInventoryLine[] lines) =>
        fixture.Client.PutAsJsonAsync($"/api/inventory/reservations/{order}", new ReserveInventoryBody(lines), TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> ReleaseAsync(Guid order) =>
        fixture.Client.DeleteAsync($"/api/inventory/reservations/{order}", TestContext.Current.CancellationToken);
}
