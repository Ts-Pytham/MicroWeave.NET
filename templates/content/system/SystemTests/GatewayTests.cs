using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using FluentAssertions;

namespace BlueprintSystem.SystemTests;

public sealed class GatewayTests
{
    [Fact]
    public async Task Gateway_RoutesToEveryRegisteredModule()
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(4));
        var token = deadline.Token;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.SystemEntryProjectTypeToken_AppHost>(token);
        var resources = builder.Resources.Where(resource => resource.Name.EndsWith("-migrations", StringComparison.Ordinal))
            .Select(resource => resource.Name[..^"-migrations".Length]).ToArray();
        resources.Should().Contain("starter");
        var expected = Environment.GetEnvironmentVariable("MICROWEAVE_EXPECTED_SERVICE");
        if (expected is not null)
        {
            resources.Should().Contain(expected);
        }

        await using var app = await builder.BuildAsync(token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("gateway", token);
        using var gateway = app.CreateHttpClient("gateway");
        var id = Guid.NewGuid();
        foreach (var resource in resources)
        {
            var path = $"/api/{resource}/entries/{id}";
            using var saved = await gateway.PutAsJsonAsync(path, new { Value = resource }, token);
            saved.StatusCode.Should().Be(HttpStatusCode.NoContent);
            var generatedCorrelationId = saved.Headers.GetValues("X-Correlation-Id").Should().ContainSingle().Which;
            Guid.TryParseExact(generatedCorrelationId, "D", out var generatedId).Should().BeTrue();
            generatedId.Should().NotBeEmpty();
        }

        foreach (var resource in resources)
        {
            var correlationId = Guid.NewGuid().ToString("D");
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/{resource}/entries/{id}");
            request.Headers.Add("X-Correlation-Id", correlationId);
            using var response = await gateway.SendAsync(request, token);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.GetValues("X-Correlation-Id").Should().ContainSingle().Which.Should().Be(correlationId);
            var read = await response.Content.ReadFromJsonAsync<JsonElement>(token);
            read.GetProperty("value").GetString().Should().Be(resource);
        }
    }
}
