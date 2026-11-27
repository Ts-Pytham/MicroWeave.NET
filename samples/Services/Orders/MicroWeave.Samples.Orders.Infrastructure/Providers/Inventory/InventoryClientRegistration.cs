using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using MicroWeave.Samples.Orders.Application.GetInventoryAvailability;
using Polly;

namespace MicroWeave.Samples.Orders.Infrastructure.Providers.Inventory;

public static class InventoryClientRegistration
{
    public static IServiceCollection AddInventoryAvailabilityClient(this IServiceCollection services)
    {
        services.AddServiceDiscovery();
        var inventory = services.AddHttpClient<IInventoryAvailability, InventoryAvailabilityClient>(client =>
        {
            client.BaseAddress = new Uri("http://inventory");
            client.Timeout = TimeSpan.FromSeconds(5);
        });
        inventory.AddStandardResilienceHandler(options =>
        {
            options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(4);
            options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(1);
            options.Retry.MaxRetryAttempts = 2;
            options.Retry.Delay = TimeSpan.FromMilliseconds(100);
            options.Retry.BackoffType = DelayBackoffType.Exponential;
            options.Retry.UseJitter = true;
            options.Retry.DisableForUnsafeHttpMethods();
            options.CircuitBreaker.MinimumThroughput = 4;
            options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
            options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(5);
        });
        inventory.AddServiceDiscovery();
        return services;
    }
}
