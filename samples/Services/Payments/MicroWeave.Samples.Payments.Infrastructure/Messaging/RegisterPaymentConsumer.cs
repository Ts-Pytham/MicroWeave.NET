using MassTransit;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Contracts.Payments.V1;
using MicroWeave.Samples.Payments.Application.RegisterPayment;

namespace MicroWeave.Samples.Payments.Infrastructure.Messaging;

internal sealed class RegisterPaymentConsumer(IUseCase<RegisterPaymentRequest, Result> useCase)
    : IConsumer<RegisterPaymentV1>
{
    public async Task Consume(ConsumeContext<RegisterPaymentV1> context)
    {
        var message = context.Message;
        var request = new RegisterPaymentRequest(message.OrderId, message.Amount, message.Currency);
        var result = await useCase.ExecuteAsync(request, context.CancellationToken);
        await context.Publish(new PaymentRegistrationEvaluatedV1(message.OrderId, result.IsSuccess,
            result.IsSuccess ? null : result.Error.Code), publish => publish.CorrelationId = context.CorrelationId ?? message.OrderId,
            context.CancellationToken);
    }
}
