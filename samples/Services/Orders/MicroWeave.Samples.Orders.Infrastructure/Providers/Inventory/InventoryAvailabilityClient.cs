using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace MicroWeave.Samples.Orders.Infrastructure.Providers.Inventory;

internal sealed class InventoryAvailabilityClient(HttpClient client, ILogger<InventoryAvailabilityClient> logger)
    : IInventoryAvailability
{
    public async Task<GetInventoryAvailabilityResponse?> ReadAsync(
        GetInventoryAvailabilityRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync($"/api/inventory/stock/{request.ProductId}", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            var stock = await response.Content.ReadFromJsonAsync<GetInventoryAvailabilityResponse>(cancellationToken);
            return stock?.ProductId == request.ProductId
                ? stock
                : throw new JsonException("Inventory returned a response for a different product.");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or
            TimeoutRejectedException or BrokenCircuitException or Polly.RateLimiting.RateLimiterRejectedException ||
            (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Inventory availability failed for {ProductId}", request.ProductId);
            throw new InventoryUnavailableException(exception);
        }
    }
}
