using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Contracts;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;
using MicroWeave.Samples.Orders.Infrastructure.Workflows;

namespace MicroWeave.Samples.Orders.Infrastructure.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddOrdersMessaging(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<OrderWorkflowOptions>()
            .Validate(options => options.StepTimeout > TimeSpan.Zero && options.CompensationInterval > TimeSpan.Zero,
                "Workflow timeouts must be positive.")
            .ValidateOnStart();
        services.AddScoped<OrderWorkflowCoordinator>();
        services.AddHostedService<OrderWorkflowDeadlineWorker>();
        return services.AddPostgreSqlRabbitMqMessaging<OrdersDbContext>(bus =>
            bus.AddConsumer<OrderWorkflowConsumer>().Endpoint(endpoint => endpoint.Name = WorkflowQueues.Orders));
    }
}
