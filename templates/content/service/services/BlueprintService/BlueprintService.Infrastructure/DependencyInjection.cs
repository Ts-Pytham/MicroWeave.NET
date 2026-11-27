using BlueprintService.Application;
using BlueprintService.Infrastructure.Persistence;
using MicroWeave.Messaging.MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BlueprintService.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<ServiceDbContext>((provider, options) =>
        {
            var connection = provider.GetRequiredService<IConfiguration>().GetConnectionString("Database")
                ?? throw new InvalidOperationException("Configure ConnectionStrings:Database.");
            options.UseNpgsql(connection);
        });
        services.AddScoped<IEntryStore, PostgreSqlEntryStore>();
        services.AddPostgreSqlRabbitMqMessaging<ServiceDbContext>();
    }
}
