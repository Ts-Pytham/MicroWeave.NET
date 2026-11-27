using System.Net;
using System.Net.Http.Json;
using BlueprintService.Application.GetEntry;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BlueprintService.IntegrationTests;

public sealed class ApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Entry_PersistsAndReplaysOnlyTheSameValue()
    {
        var token = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var path = $"/api/blueprint-service/entries/{id}";
        using var initial = await fixture.Client.PutAsJsonAsync(path, new { Value = "Example" }, token);
        using var replay = await fixture.Client.PutAsJsonAsync(path, new { Value = "Example" }, token);
        using var changed = await fixture.Client.PutAsJsonAsync(path, new { Value = "Changed" }, token);
        initial.StatusCode.Should().Be(HttpStatusCode.NoContent);
        replay.StatusCode.Should().Be(HttpStatusCode.NoContent);
        changed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await fixture.Client.GetFromJsonAsync<GetEntryResponse>(path, token))
            .Should().Be(new GetEntryResponse(id, "Example"));
    }

    [Fact]
    public async Task Health_ReportsReadinessFailureWithoutFailingLiveness()
    {
        var token = TestContext.Current.CancellationToken;
        await using var host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddHealthChecks().AddCheck("unavailable", () => HealthCheckResult.Unhealthy(), tags: ["ready"])));
        using var client = host.CreateClient();

        using var readiness = await client.GetAsync("/health", token);
        using var liveness = await client.GetAsync("/alive", token);

        readiness.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        liveness.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
