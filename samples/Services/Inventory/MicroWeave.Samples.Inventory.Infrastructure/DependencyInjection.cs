using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Inventory.Application;
using MicroWeave.Samples.Inventory.Infrastructure.Persistence;

namespace MicroWeave.Samples.Inventory.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryPersistence(this IServiceCollection services)
    {
        services.AddDbContext<InventoryDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Inventory")
                ?? throw new InvalidOperationException("ConnectionStrings:Inventory must be configured.");
            options.UseNpgsql(connectionString);
        });
        services.AddScoped<IInventoryStore, PostgreSqlInventoryStore>();
        return services;
    }
}
