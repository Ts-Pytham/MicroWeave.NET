using FluentValidation;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Application.GetPayment;

namespace MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;

internal sealed class RecordPaymentOutcomeUseCase(IPaymentStore store, IValidator<RecordPaymentOutcomeRequest> validator)
    : IUseCase<RecordPaymentOutcomeRequest, Result>
{
    public async Task<Result> ExecuteAsync(RecordPaymentOutcomeRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result.Failure(new Error("payments.outcome.invalid", validation.Errors[0].ErrorMessage, ErrorKind.Validation));
        }

        var payment = await store.FindAsync(request.OrderId, cancellationToken);
        if (payment is null)
        {
            return Result.Failure(PaymentErrors.NotFound);
        }

        var result = request.Outcome switch
        {
            PaymentOutcome.Charged => payment.RecordCharge(request.Reference!),
            PaymentOutcome.Declined => payment.RecordDecline(request.Reference!),
            PaymentOutcome.NotCharged => payment.CancelWithoutCharge(),
            PaymentOutcome.Refunded => payment.RecordRefund(request.Reference!),
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };

        return result.IsSuccess ? await store.SaveAsync(cancellationToken) : result;
    }
}
