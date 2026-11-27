using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Orders.Application;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;

namespace MicroWeave.Samples.Orders.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersPersistence(this IServiceCollection services)
    {
        services.AddDbContext<OrdersDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Orders")
                ?? throw new InvalidOperationException("ConnectionStrings:Orders must be configured.");
            options.UseNpgsql(connectionString);
        });
        services.AddScoped<IOrderStore, PostgreSqlOrderStore>();
        return services;
    }
}
