using FluentValidation;

namespace MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;

internal sealed class RecordPaymentOutcomeRequestValidator : AbstractValidator<RecordPaymentOutcomeRequest>
{
    public RecordPaymentOutcomeRequestValidator()
    {
        RuleFor(request => request.OrderId).NotEmpty();
        RuleFor(request => request.Outcome).IsInEnum();
        RuleFor(request => request.Reference)
            .NotEmpty()
            .MaximumLength(256)
            .When(request => request.Outcome != PaymentOutcome.NotCharged);
        RuleFor(request => request.Reference)
            .Null()
            .When(request => request.Outcome == PaymentOutcome.NotCharged);
    }
}
