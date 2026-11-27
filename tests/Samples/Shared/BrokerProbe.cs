using System.Threading.Channels;
using MassTransit;

namespace MicroWeave.Samples.Testing;

internal sealed class BrokerProbe<T>(string connectionString) : IAsyncDisposable where T : class
{
    private readonly Channel<(T Message, Guid? CorrelationId)> _messages = Channel.CreateUnbounded<(T, Guid?)>();
    private IBusControl? _bus;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _bus = Bus.Factory.CreateUsingRabbitMq(transport =>
        {
            transport.Host(new Uri(connectionString));
            transport.ReceiveEndpoint($"test-{Guid.NewGuid():N}", endpoint =>
                endpoint.Handler<T>(context =>
                {
                    _messages.Writer.TryWrite((context.Message, context.CorrelationId));
                    return Task.CompletedTask;
                }));
        });
        await _bus.StartAsync(cancellationToken);
    }

    public async Task SendAsync<TCommand>(string queue, TCommand message, Guid messageId, Guid correlationId,
        CancellationToken cancellationToken) where TCommand : class
    {
        var endpoint = await _bus!.GetSendEndpoint(new Uri($"queue:{queue}"));
        await endpoint.Send(message, context =>
        {
            context.MessageId = messageId;
            context.CorrelationId = correlationId;
        }, cancellationToken);
    }

    public ValueTask<(T Message, Guid? CorrelationId)> ReceiveAsync(CancellationToken cancellationToken) =>
        _messages.Reader.ReadAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_bus is not null)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await _bus.StopAsync(deadline.Token);
        }
    }
}
