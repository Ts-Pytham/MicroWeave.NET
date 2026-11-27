using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Messaging.MassTransit;

namespace MicroWeave.Samples.Inventory.Infrastructure;

public static class MessagingRegistration
{
    public static IServiceCollection AddInventoryMessaging(this IServiceCollection services) =>
        services.AddPostgreSqlRabbitMqMessaging<InventoryDbContext>(bus =>
            bus.AddConsumer<ReserveInventoryConsumer>().Endpoint(endpoint => endpoint.Name = "inventory-reserve-v1"));
}
