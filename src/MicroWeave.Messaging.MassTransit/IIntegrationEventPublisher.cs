namespace MicroWeave.Messaging.MassTransit;

public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(TEvent message, Guid correlationId, CancellationToken cancellationToken)
        where TEvent : class;
}
