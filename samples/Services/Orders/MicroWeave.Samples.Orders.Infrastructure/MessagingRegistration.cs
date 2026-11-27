using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Messaging.MassTransit;

namespace MicroWeave.Samples.Orders.Infrastructure;

public static class MessagingRegistration
{
    public static IServiceCollection AddOrdersMessaging(this IServiceCollection services) =>
        services.AddPostgreSqlRabbitMqMessaging<OrdersDbContext>();
}
