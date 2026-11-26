using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MicroWeave.Samples.ServiceDefaults;

namespace MicroWeave.Samples.Hosting;

internal static class PostgreSqlHosting
{
    public static void AddPostgreSqlReadiness<TContext>(this IServiceCollection services) where TContext : DbContext
    {
        services.AddHealthChecks().AddCheck<PostgreSqlReadinessCheck<TContext>>(
            "postgres", tags: [ServiceDefaultsExtensions.ReadinessTag], timeout: TimeSpan.FromSeconds(5));
    }

    public static async Task<bool> RunMigrationsIfRequestedAsync<TContext>(this WebApplication app)
        where TContext : DbContext
    {
        if (!app.Configuration.GetValue<bool>("migrate-only"))
        {
            return false;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<TContext>();
        var cancellationToken = app.Lifetime.ApplicationStopping;
        app.Logger.LogInformation("Applying database migrations for {Context}", typeof(TContext).Name);
        await database.Database.MigrateAsync(cancellationToken);
        app.Logger.LogInformation("Database migrations completed for {Context}", typeof(TContext).Name);
        return true;
    }

    private sealed class PostgreSqlReadinessCheck<TContext>(TContext database) : IHealthCheck
        where TContext : DbContext
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            return await database.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("PostgreSQL is unavailable.");
        }
    }
}
