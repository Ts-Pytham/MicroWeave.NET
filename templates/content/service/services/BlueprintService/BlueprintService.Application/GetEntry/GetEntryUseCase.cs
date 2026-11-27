using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace BlueprintService.Application.GetEntry;

internal sealed class GetEntryUseCase(IEntryStore store) : IUseCase<GetEntryRequest, Result<GetEntryResponse>>
{
    public async Task<Result<GetEntryResponse>> ExecuteAsync(GetEntryRequest request, CancellationToken cancellationToken = default)
    {
        var entry = await store.ReadAsync(request.Id, cancellationToken);
        return entry is null
            ? Result<GetEntryResponse>.Failure(new Error("entries.missing", "Entry was not found.", ErrorKind.NotFound))
            : Result<GetEntryResponse>.Success(new GetEntryResponse(entry.Id, entry.Value));
    }
}
