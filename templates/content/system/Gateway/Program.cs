using System.Globalization;
using System.Threading.RateLimiting;
using MicroWeave.Gateway;
using MicroWeave.ServiceDefaults;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Ocelot.ServiceDiscovery;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "services.json"), optional: false);
var routes = new Dictionary<string, string?>
{
    ["GlobalConfiguration:DownstreamScheme"] = "http",
    ["GlobalConfiguration:ServiceDiscoveryProvider:Type"] = nameof(AspireServiceDiscoveryProvider),
    ["GlobalConfiguration:LoadBalancerOptions:Type"] = "RoundRobin",
    ["GlobalConfiguration:QoSOptions:Timeout"] = "6000",
    ["GlobalConfiguration:QoSOptions:MinimumThroughput"] = "3",
    ["GlobalConfiguration:QoSOptions:BreakDuration"] = "3000"
};
var index = 0;
foreach (var module in builder.Configuration.GetSection("Modules").GetChildren())
{
    var key = module["Resource"] ?? throw new InvalidOperationException("A module resource name is required.");
    var prefix = $"Routes:{index++}";
    var path = $"/api/{key}/entries/{{id}}";
    routes[$"{prefix}:ServiceName"] = key;
    routes[$"{prefix}:UpstreamPathTemplate"] = path;
    routes[$"{prefix}:DownstreamPathTemplate"] = path;
    routes[$"{prefix}:UpstreamHttpMethod:0"] = "GET";
    routes[$"{prefix}:UpstreamHttpMethod:1"] = "PUT";
}
builder.Configuration.AddInMemoryCollection(routes);
builder.AddServiceDefaults();
builder.Services.AddSingleton<ServiceDiscoveryFinderDelegate>((services, _, route) =>
    new AspireServiceDiscoveryProvider(services.GetRequiredService<IConfiguration>(), route.ServiceName));
builder.Services.AddOcelot(builder.Configuration).AddQualityOfService();
builder.Services.AddHealthChecks()
    .AddAspireServiceDiscoveryReadinessCheck(builder.Configuration, ServiceDefaultsExtensions.ReadinessTag);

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
