using MassTransit;
using MicroWeave.Samples.Contracts;
using Microsoft.Extensions.DependencyInjection;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Inventory.Infrastructure.Persistence;

namespace MicroWeave.Samples.Inventory.Infrastructure.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddInventoryMessaging(this IServiceCollection services) =>
        services.AddPostgreSqlRabbitMqMessaging<InventoryDbContext>(bus =>
        {
            bus.AddConsumer<ReserveInventoryConsumer>().Endpoint(endpoint => endpoint.Name = WorkflowQueues.ReserveInventory);
            bus.AddConsumer<ReleaseInventoryConsumer>().Endpoint(endpoint => endpoint.Name = WorkflowQueues.ReleaseInventory);
        });
}
