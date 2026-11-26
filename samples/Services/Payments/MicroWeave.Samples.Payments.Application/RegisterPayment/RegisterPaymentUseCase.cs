using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.Application.RegisterPayment;

internal sealed class RegisterPaymentUseCase(IPaymentStore store) : IUseCase<RegisterPaymentRequest, Result>
{
    public async Task<Result> ExecuteAsync(RegisterPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var payment = Payment.Create(request.OrderId, request.Amount, request.Currency);
        return payment.IsSuccess
            ? await store.AddAsync(payment.Value, cancellationToken)
            : Result.Failure(payment.Error);
    }
}
