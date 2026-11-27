using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Infrastructure.Persistence;

namespace MicroWeave.Samples.Payments.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsPersistence(this IServiceCollection services)
    {
        services.AddDbContext<PaymentsDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Payments")
                ?? throw new InvalidOperationException("ConnectionStrings:Payments must be configured.");
            options.UseNpgsql(connectionString);
        });
        services.AddScoped<IPaymentStore, PostgreSqlPaymentStore>();
        return services;
    }
}
