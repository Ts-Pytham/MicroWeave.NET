using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Orders.Application;
using MicroWeave.Samples.Orders.Application.CreateOrder;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Orders.Infrastructure;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;
using MicroWeave.Samples.Testing;
using Npgsql;

namespace MicroWeave.Samples.Orders.IntegrationTests;

public sealed class OrdersApiFixture() : PostgreSqlApiFixture<OrdersDbContext>("Orders");

public sealed class OrdersApiTests(OrdersApiFixture fixture) : IClassFixture<OrdersApiFixture>
{
    [Fact]
    public async Task Health_MissingDatabaseFailsReadinessWhileProcessStaysAlive()
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            Database = $"missing_{Guid.NewGuid():N}"
        };
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Orders"] = connection.ConnectionString,
                    ["ConnectionStrings:rabbitmq"] = fixture.BrokerConnectionString
                })));
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var readiness = await client.GetAsync("/health", cancellationToken);
        using var liveness = await client.GetAsync("/alive", cancellationToken);

        readiness.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        liveness.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_ReplaysEquivalentRequestsAndRejectsAChangedPayload()
    {
        var customer = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        CreateOrderLine[] lines = [new(Guid.NewGuid(), 2, 5.5m), new(Guid.NewGuid(), 1, 2m)];

        using var first = await CreateAsync(customer, key, lines);
        using var replay = await CreateAsync(customer, key, [lines[1], lines[0] with { UnitPrice = 5.50m }]);
        using var conflict = await CreateAsync(customer, key, [lines[0] with { Quantity = 3 }, lines[1]]);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        replay.Headers.Location.Should().Be(first.Headers.Location);
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var cancellationToken = TestContext.Current.CancellationToken;
        var problem = await conflict.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        problem.Should().NotBeNull();
        problem!.Extensions["code"]!.ToString().Should().Be("orders.request.key_conflict");

        var summary = await fixture.Client.GetFromJsonAsync<GetOrderResponse>(first.Headers.Location, cancellationToken);
        summary.Should().NotBeNull();
        summary!.Total.Should().Be(13m);
        summary.Status.Should().Be(OrderStatus.Pending);
    }

    [Fact]
    public async Task Create_ConcurrentRequestsKeepOnlyTheWinningOrder()
    {
        var customer = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        var lines = OneLine();
        var responses = await Task.WhenAll(CreateAsync(customer, key, lines), CreateAsync(customer, key, lines));

        foreach (var response in responses)
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        responses[0].Headers.Location.Should().Be(responses[1].Headers.Location);
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var query = new NpgsqlCommand("SELECT count(*) FROM orders WHERE customer_id = $1", database);
        query.Parameters.Add(new NpgsqlParameter { Value = customer });
        (await query.ExecuteScalarAsync(cancellationToken)).Should().Be(1L);
    }

    [Fact]
    public async Task Create_InvalidRequestReturnsProblemDetails()
    {
        using var response = await CreateAsync(Guid.NewGuid(), "", []);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        problem.Should().NotBeNull();
        problem!.Extensions["code"]!.ToString().Should().Be("orders.request.invalid");
    }

    [Fact]
    public async Task Cancel_PersistsThePendingStateAndRejectsAStaleWrite()
    {
        using var creation = await CreateAsync(Guid.NewGuid(), Guid.NewGuid().ToString("N"), OneLine());
        var cancellationToken = TestContext.Current.CancellationToken;
        var created = (await creation.Content.ReadFromJsonAsync<OrderCreatedResponse>(cancellationToken))!;
        await using var scopeA = fixture.Services.CreateAsyncScope();
        await using var scopeB = fixture.Services.CreateAsyncScope();
        var storeA = scopeA.ServiceProvider.GetRequiredService<IOrderStore>();
        var storeB = scopeB.ServiceProvider.GetRequiredService<IOrderStore>();

        var winner = (await storeA.FindAsync(created.Id, cancellationToken))!;
        var stale = (await storeB.FindAsync(created.Id, cancellationToken))!;
        winner.RequestCancellation().IsSuccess.Should().BeTrue();
        stale.MarkInventoryReserved().IsSuccess.Should().BeTrue();

        (await storeA.SaveAsync(cancellationToken)).IsSuccess.Should().BeTrue();
        (await storeB.SaveAsync(cancellationToken)).Error!.Code.Should().Be("orders.version.conflict");
        using var replay = await fixture.Client.PostAsync($"/api/orders/{created.Id}/cancellation", null, cancellationToken);
        replay.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var summary = await fixture.Client.GetFromJsonAsync<GetOrderResponse>(creation.Headers.Location, cancellationToken);
        summary!.Status.Should().Be(OrderStatus.CancellationPending);
    }

    private async Task<HttpResponseMessage> CreateAsync(Guid customer, string key, CreateOrderLine[] lines)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new CreateOrderBody(customer, "USD", lines))
        };
        request.Headers.Add("Idempotency-Key", key);
        return await fixture.Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static CreateOrderLine[] OneLine() => [new(Guid.NewGuid(), 2, 5m)];
}
