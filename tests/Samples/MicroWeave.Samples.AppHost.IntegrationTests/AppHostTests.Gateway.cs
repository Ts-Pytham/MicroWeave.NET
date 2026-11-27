using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using FluentAssertions;
using MicroWeave.Samples.Inventory.Application.GetStock;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

namespace MicroWeave.Samples.AppHost.IntegrationTests;

public sealed partial class AppHostTests
{
    private static async Task VerifyGatewayAsync(DistributedApplication app, CancellationToken cancellationToken)
    {
        await app.ResourceNotifications.WaitForResourceHealthyAsync("gateway", cancellationToken);
        using var gateway = app.CreateHttpClient("gateway");
        using var health = await gateway.GetAsync("/health", cancellationToken);
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        using var alive = await gateway.GetAsync("/alive", cancellationToken);
        alive.StatusCode.Should().Be(HttpStatusCode.OK);

        var product = Guid.NewGuid();
        var stockPath = $"/api/inventory/stock/{product}";
        using var registered = await gateway.PutAsJsonAsync(stockPath, new { Quantity = 5 }, cancellationToken);
        registered.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var inventory = app.CreateHttpClient("inventory");
        using var replica = app.CreateHttpClient("inventory-replica");
        var primaryId = await ReadInstanceAsync(inventory);
        var replicaId = await ReadInstanceAsync(replica);
        primaryId.Should().NotBe(replicaId);
        inventory.BaseAddress.Should().NotBe(replica.BaseAddress);

        var hits = new List<string>();
        for (var index = 0; index < 6; index++)
        {
            hits.Add(await ReadInstanceAsync(gateway));
        }

        hits.GroupBy(instance => instance).ToDictionary(group => group.Key, group => group.Count())
            .Should().BeEquivalentTo(new Dictionary<string, int> { [primaryId] = 3, [replicaId] = 3 });
        hits.Zip(hits.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);

        var correlationId = Guid.NewGuid().ToString("D");
        using var lookup = new HttpRequestMessage(HttpMethod.Get, $"/api/orders/availability/{product}");
        lookup.Headers.Add("X-Correlation-Id", correlationId);
        using var reply = await gateway.SendAsync(lookup, cancellationToken);
        reply.StatusCode.Should().Be(HttpStatusCode.OK);
        reply.Headers.GetValues("X-Correlation-Id").Should().ContainSingle().Which.Should().Be(correlationId);
        var available = await reply.Content.ReadFromJsonAsync<GetInventoryAvailabilityResponse>(cancellationToken);
        available.Should().Be(new GetInventoryAvailabilityResponse(product, 5));

        using var unlisted = await gateway.GetAsync("/api/inventory/internal", cancellationToken);
        unlisted.StatusCode.Should().Be(HttpStatusCode.NotFound);

        async Task<string> ReadInstanceAsync(HttpClient client)
        {
            using var response = await client.GetAsync(stockPath, cancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<GetStockResponse>(cancellationToken);
            body!.AvailableQuantity.Should().Be(5);
            return response.Headers.GetValues("X-Inventory-Instance").Single();
        }
    }

    private static async Task VerifyRateLimitAsync(DistributedApplication app, CancellationToken cancellationToken)
    {
        using var gateway = app.CreateHttpClient("gateway");
        HttpStatusCode lastStatus = default;
        for (var index = 0; index < 300; index++)
        {
            using var response = await gateway.GetAsync("/api/unknown", cancellationToken);
            lastStatus = response.StatusCode;
            if (lastStatus == HttpStatusCode.TooManyRequests)
            {
                response.Headers.RetryAfter!.Delta.Should().BeGreaterThan(TimeSpan.Zero);
                break;
            }
        }

        lastStatus.Should().Be(HttpStatusCode.TooManyRequests);
        using var health = await gateway.GetAsync("/health", cancellationToken);
        health.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task VerifyQualityOfServiceAsync(
        DistributedApplication app, Func<int> downstreamCalls, CancellationToken cancellationToken)
    {
        using var gateway = app.CreateHttpClient("gateway");
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using var timedOut = await gateway.PutAsync("/api/test-slow-write", null, cancellationToken);
            timedOut.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            downstreamCalls().Should().Be(attempt, "the gateway forwards each write once");
        }

        using var blocked = await gateway.PutAsync("/api/test-slow-write", null, cancellationToken);
        blocked.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        downstreamCalls().Should().Be(3, "the open circuit prevents a downstream call");

        await Task.Delay(TimeSpan.FromMilliseconds(1100), cancellationToken);
        var correlationId = Guid.NewGuid().ToString("D");
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/test-slow-write");
        request.Headers.Add("X-Correlation-Id", correlationId);
        using var recovered = await gateway.SendAsync(request, cancellationToken);
        recovered.StatusCode.Should().Be(HttpStatusCode.NoContent);
        recovered.Headers.GetValues("X-Observed-Correlation-Id").Should().ContainSingle().Which.Should().Be(correlationId);
        downstreamCalls().Should().Be(4);
    }
}
