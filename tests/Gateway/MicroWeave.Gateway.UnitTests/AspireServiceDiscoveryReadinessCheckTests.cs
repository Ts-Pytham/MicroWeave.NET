using FluentAssertions;
using MicroWeave.Gateway;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MicroWeave.Gateway.UnitTests;

public sealed class AspireServiceDiscoveryReadinessCheckTests
{
    [Fact]
    public async Task ConfiguredRoutesWithDestinations_AreHealthy()
    {
        var report = await CheckHealthAsync(new Dictionary<string, string?>
        {
            ["Routes:0:ServiceName"] = "inventory",
            ["services:inventory:http:0"] = "http://localhost:5001/"
        });

        report.Status.Should().Be(HealthStatus.Healthy);
        report.Entries.Should().ContainKey("downstream-configuration");
    }

    [Fact]
    public async Task ConfiguredRouteWithoutDestination_IsUnhealthy()
    {
        var report = await CheckHealthAsync(new Dictionary<string, string?>
        {
            ["Routes:0:ServiceName"] = "inventory"
        });

        report.Status.Should().Be(HealthStatus.Unhealthy);
        report.Entries["downstream-configuration"].Description
            .Should().Be("A gateway route has no configured downstream address.");
    }

    [Fact]
    public async Task NoConfiguredRoutes_IsUnhealthy()
    {
        var report = await CheckHealthAsync([]);

        report.Status.Should().Be(HealthStatus.Unhealthy);
    }

    private static async Task<HealthReport> CheckHealthAsync(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHealthChecks()
            .AddAspireServiceDiscoveryReadinessCheck(configuration, "ready");
        await using var provider = services.BuildServiceProvider();

        return await provider.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => registration.Tags.Contains("ready"));
    }
}
