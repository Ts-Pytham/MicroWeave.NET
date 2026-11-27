using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MicroWeave.Gateway;

public static class AspireServiceDiscoveryReadinessCheckExtensions
{
    public static IHealthChecksBuilder AddAspireServiceDiscoveryReadinessCheck(
        this IHealthChecksBuilder builder,
        IConfiguration configuration,
        string readinessTag)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(readinessTag);

        return builder.AddCheck("downstream-configuration", () =>
        {
            var services = configuration.GetSection("Routes").GetChildren()
                .Select(route => route["ServiceName"]).OfType<string>().Distinct().ToArray();
            return services.Length > 0 && services.All(service =>
                AspireServiceDiscoveryProvider.ReadServices(configuration, service).Count > 0)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("A gateway route has no configured downstream address.");
        }, tags: [readinessTag]);
    }
}
