using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Payments.Application.GetPayment;

internal sealed class GetPaymentUseCase(IPaymentStore store) : IUseCase<GetPaymentRequest, Result<GetPaymentResponse>>
{
    public async Task<Result<GetPaymentResponse>> ExecuteAsync(GetPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var payment = await store.ReadAsync(request.OrderId, cancellationToken);
        return payment is null
            ? Result<GetPaymentResponse>.Failure(PaymentErrors.NotFound)
            : Result<GetPaymentResponse>.Success(payment);
    }
}
