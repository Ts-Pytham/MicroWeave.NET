using BlueprintService.Domain;
using FluentValidation;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace BlueprintService.Application.PutEntry;

internal sealed class PutEntryUseCase(IEntryStore store, IValidator<PutEntryRequest> validator)
    : IUseCase<PutEntryRequest, Result>
{
    public async Task<Result> ExecuteAsync(PutEntryRequest request, CancellationToken cancellationToken = default)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        return result.IsValid
            ? await store.PutAsync(new Entry(request.Id, request.Value!), cancellationToken)
            : Result.Failure(new Error("entries.invalid", result.Errors[0].ErrorMessage, ErrorKind.Validation));
    }
}
