using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

namespace MicroWeave.Samples.Orders.IntegrationTests;

public sealed class InventoryAvailabilityHttpTests(OrdersApiFixture fixture) : IClassFixture<OrdersApiFixture>
{
    [Fact]
    public async Task Availability_RetriesAReadAfter503AndReturns404WithoutRetry()
    {
        var available = Guid.NewGuid();
        var absent = Guid.NewGuid();
        var handler = new InventoryResponses(available);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Orders"] = fixture.ConnectionString,
                    ["ConnectionStrings:rabbitmq"] = fixture.BrokerConnectionString,
                    ["services:inventory:http:0"] = "http://inventory.test:8123"
                }));
            builder.ConfigureServices(services => services.AddHttpClient(nameof(IInventoryAvailability))
                .ConfigurePrimaryHttpMessageHandler(() => handler));
        });
        using var client = factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;

        using var found = await client.GetAsync($"/api/orders/availability/{available}", cancellationToken);
        found.StatusCode.Should().Be(HttpStatusCode.OK);
        var stock = await found.Content.ReadFromJsonAsync<GetInventoryAvailabilityResponse>(cancellationToken);
        stock.Should().Be(new GetInventoryAvailabilityResponse(available, 7));

        using var missing = await client.GetAsync($"/api/orders/availability/{absent}", cancellationToken);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        handler.Requests.Should().Equal(
            $"http://inventory.test:8123/api/inventory/stock/{available}",
            $"http://inventory.test:8123/api/inventory/stock/{available}",
            $"http://inventory.test:8123/api/inventory/stock/{absent}");
    }

    private sealed class InventoryResponses(Guid product) : HttpMessageHandler
    {
        private readonly List<string> _requests = [];

        public IReadOnlyList<string> Requests => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Method.Should().Be(HttpMethod.Get);
            var uri = request.RequestUri!;
            _requests.Add(uri.AbsoluteUri);
            var response = _requests.Count == 1
                ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                : uri.AbsolutePath.EndsWith(product.ToString(), StringComparison.Ordinal)
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new GetInventoryAvailabilityResponse(product, 7))
                    }
                    : new HttpResponseMessage(HttpStatusCode.NotFound);
            return Task.FromResult(response);
        }
    }
}
