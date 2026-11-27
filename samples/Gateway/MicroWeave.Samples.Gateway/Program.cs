using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MicroWeave.Samples.Gateway;
using MicroWeave.Samples.ServiceDefaults;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Ocelot.ServiceDiscovery;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args);
builder.AddServiceDefaults();
builder.Services.AddSingleton<ServiceDiscoveryFinderDelegate>((services, _, route) =>
    new AspireServiceDiscoveryProvider(services.GetRequiredService<IConfiguration>(), route.ServiceName));
builder.Services.AddOcelot(builder.Configuration).AddQualityOfService();
builder.Services.AddHealthChecks().AddCheck("downstream-configuration", () =>
{
    var services = builder.Configuration.GetSection("Routes").GetChildren()
        .Select(route => route["ServiceName"]).OfType<string>().Distinct().ToArray();
    return services.Length > 0 && services.All(service =>
        AspireServiceDiscoveryProvider.ReadServices(builder.Configuration, service).Count > 0)
        ? HealthCheckResult.Healthy()
        : HealthCheckResult.Unhealthy("A gateway route has no configured downstream address.");
}, tags: [ServiceDefaultsExtensions.ReadinessTag]);

var permits = builder.Configuration.GetValue("Gateway:RequestsPerWindow", 240);
var window = builder.Configuration.GetValue("Gateway:RateLimitWindow", TimeSpan.FromMinutes(1));
if (permits <= 0 || window <= TimeSpan.Zero)
{
    throw new InvalidOperationException("Gateway rate limit and window must be positive.");
}

builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.StartsWithSegments("/api")
            ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
                new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 })
            : RateLimitPartition.GetNoLimiter("health-and-other-paths"));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(delay.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    };
});

await using var app = builder.Build();
app.MapServiceHealth();
app.UseMiddleware<CorrelationMiddleware>();
app.UseRateLimiter();

var proxy = ((IApplicationBuilder)app).New();
await proxy.UseOcelot();
var forward = proxy.Build();
app.Use((context, next) => context.Request.Path.StartsWithSegments("/api") ? forward(context) : next(context));

await app.RunAsync();
