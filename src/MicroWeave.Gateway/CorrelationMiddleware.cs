using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace MicroWeave.Gateway;

public sealed class CorrelationMiddleware(RequestDelegate next, ILogger<CorrelationMiddleware> logger)
{
    private const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var values = context.Request.Headers[Header];
        var id = values.Count == 1 && Guid.TryParse(values[0], out var supplied) && supplied != Guid.Empty
            ? supplied
            : Guid.NewGuid();
        var correlationId = id.ToString("D");
        context.Request.Headers[Header] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Header] = correlationId;
            return Task.CompletedTask;
        });

        using var scope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId });
        await next(context);
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            logger.LogInformation("Gateway {Method} {Path} returned {StatusCode}",
                context.Request.Method, context.Request.Path, context.Response.StatusCode);
        }
    }
}
