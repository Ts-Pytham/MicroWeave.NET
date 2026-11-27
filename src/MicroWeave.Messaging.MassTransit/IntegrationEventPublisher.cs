using MassTransit;

namespace MicroWeave.Messaging.MassTransit;

internal sealed class IntegrationEventPublisher(IPublishEndpoint endpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent message, Guid correlationId, CancellationToken cancellationToken)
        where TEvent : class =>
        endpoint.Publish(message, context => context.CorrelationId = correlationId, cancellationToken);
}
