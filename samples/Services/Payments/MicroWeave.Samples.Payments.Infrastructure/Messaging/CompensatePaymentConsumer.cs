using MassTransit;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Payments.Infrastructure.Workflows;

namespace MicroWeave.Samples.Payments.Infrastructure.Messaging;

internal sealed class CompensatePaymentConsumer(PaymentWorkflow workflow) : IConsumer<CompensatePaymentV1>
{
    public async Task Consume(ConsumeContext<CompensatePaymentV1> context)
    {
        var message = context.Message;
        var result = await workflow.CompensateAsync(message.OrderId, message.Amount, message.Currency, context.CancellationToken);
        await context.Publish(new PaymentCompensationEvaluatedV1(message.OrderId, result.IsSuccess,
            result.IsSuccess ? null : result.Error.Code), publish => publish.CorrelationId = message.OrderId, context.CancellationToken);
    }
}
