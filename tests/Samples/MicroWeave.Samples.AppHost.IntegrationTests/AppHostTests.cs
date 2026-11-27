using System.Net;
using System.Security.Cryptography;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MicroWeave.Samples.AppHost.IntegrationTests;

public sealed partial class AppHostTests
{
    [Fact]
    public async Task AppHost_StartsMigratedApisAndCompletesDistributedWorkflows()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        var cancellationToken = deadline.Token;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.MicroWeave_Samples_AppHost>(
            new DistributedApplicationTestingBuilderOptions { EnableDashboard = true }, [], cancellationToken);
        builder.CreateResourceBuilder<IResourceWithEnvironment>("orders")
            .WithEnvironment("OrderWorkflow__StepTimeout", "00:00:08")
            .WithEnvironment("OrderWorkflow__CompensationInterval", "00:00:02");
        await using var app = await builder.BuildAsync(cancellationToken);
        await app.StartAsync(cancellationToken);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("rabbitmq", cancellationToken);

        var id = Guid.NewGuid();
        (string Service, string ResourcePath)[] services =
        [
            ("orders", $"/api/orders/{id}"),
            ("inventory", $"/api/inventory/stock/{id}"),
            ("payments", $"/api/payments/{id}")
        ];

        foreach (var (service, resourcePath) in services)
        {
            await app.ResourceNotifications.WaitForResourceHealthyAsync(service, cancellationToken);
            using var client = app.CreateHttpClient(service);
            using var liveness = await client.GetAsync("/alive", cancellationToken);
            using var readiness = await client.GetAsync("/health", cancellationToken);
            using var lookup = await client.GetAsync(resourcePath, cancellationToken);

            liveness.StatusCode.Should().Be(HttpStatusCode.OK, "{0} is running", service);
            readiness.StatusCode.Should().Be(HttpStatusCode.OK, "{0} can reach its database", service);
            lookup.StatusCode.Should().Be(HttpStatusCode.NotFound, "{0} migrated its database before starting", service);
        }

        await VerifyDashboardTelemetryAsync(app, cancellationToken);
        await VerifyDistributedWorkflowAsync(app, cancellationToken);
    }

    private static async Task VerifyDashboardTelemetryAsync(
        DistributedApplication app, CancellationToken cancellationToken)
    {
        using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probeTimeout.CancelAfter(TimeSpan.FromSeconds(35));
        var probeToken = probeTimeout.Token;
        var dashboardUrl = await app.GetDashboardUrlAsync(probeToken);

        using var orders = app.CreateHttpClient("orders");
        var id = Guid.NewGuid();
        var traceId = Guid.NewGuid().ToString("N");
        var parentSpanId = RandomNumberGenerator.GetHexString(16, lowercase: true);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/orders/{id}");
        request.Headers.Add("traceparent", $"00-{traceId}-{parentSpanId}-01");
        using var lookup = await orders.SendAsync(request, probeToken);
        lookup.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var dashboard = new HttpClient { BaseAddress = new Uri(dashboardUrl.GetLeftPart(UriPartial.Authority)) };
        var dashboardKey = app.Services.GetRequiredService<IConfiguration>()["AppHost:DashboardApiKey"];
        dashboardKey.Should().NotBeNullOrWhiteSpace();
        dashboard.DefaultRequestHeaders.Add("x-api-key", dashboardKey);
        using var interval = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        do
        {
            using var trace = await dashboard.GetAsync($"/api/telemetry/traces/{traceId}", probeToken);
            if (trace.StatusCode == HttpStatusCode.NotFound)
            {
                continue;
            }

            trace.EnsureSuccessStatusCode();
            var spans = await trace.Content.ReadAsStringAsync(probeToken);
            var logs = await dashboard.GetStringAsync("/api/telemetry/logs?resource=orders", probeToken);
            if (spans.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) &&
                logs.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
        while (await interval.WaitForNextTickAsync(probeToken));
    }
}
