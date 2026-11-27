using System.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MicroWeave.Messaging.MassTransit;

public static class PostgreSqlRabbitMqMessaging
{
    public static IServiceCollection AddPostgreSqlRabbitMqMessaging<TContext>(
        this IServiceCollection services, Action<IBusRegistrationConfigurator>? registerConsumers = null)
        where TContext : DbContext
    {
        services.AddScoped<IIntegrationEventPublisher, IntegrationEventPublisher>();
        services.AddMassTransit(bus =>
        {
            registerConsumers?.Invoke(bus);
            bus.AddEntityFrameworkOutbox<TContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
                outbox.IsolationLevel = IsolationLevel.ReadCommitted;
                outbox.DuplicateDetectionWindow = TimeSpan.FromMinutes(30);
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
            });
            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry =>
                {
                    retry.Handle<NpgsqlException>(exception => exception.IsTransient);
                    retry.Handle<DbUpdateException>(exception => exception.InnerException is NpgsqlException { IsTransient: true });
                    retry.Intervals(TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500));
                });
                endpoint.UseEntityFrameworkOutbox<TContext>(context);
            });
            bus.UsingRabbitMq((context, transport) =>
            {
                var configuration = context.GetRequiredService<IConfiguration>();
                var connection = configuration.GetConnectionString("rabbitmq");
                if (!Uri.TryCreate(connection, UriKind.Absolute, out var broker) || broker.Scheme is not ("amqp" or "amqps"))
                {
                    throw new InvalidOperationException("Configure ConnectionStrings:RabbitMq with an AMQP URI.");
                }

                transport.Host(broker);
                transport.ConfigureEndpoints(context);
            });
        });

        return services;
    }

    public static void AddMessagingOutbox(this ModelBuilder model)
    {
        model.AddInboxStateEntity();
        model.AddOutboxMessageEntity();
        model.AddOutboxStateEntity();
    }
}
