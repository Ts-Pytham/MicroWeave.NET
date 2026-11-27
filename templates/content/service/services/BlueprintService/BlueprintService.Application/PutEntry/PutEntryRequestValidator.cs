using FluentValidation;

namespace BlueprintService.Application.PutEntry;

public sealed class PutEntryRequestValidator : AbstractValidator<PutEntryRequest>
{
    public PutEntryRequestValidator()
    {
        RuleFor(request => request.Id).NotEmpty();
        RuleFor(request => request.Value).NotEmpty().MaximumLength(200);
    }
}
