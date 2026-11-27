using BlueprintService.Domain;
using MicroWeave.Core.Results;

namespace BlueprintService.Application;

public interface IEntryStore
{
    Task<Result> PutAsync(Entry entry, CancellationToken cancellationToken);
    Task<Entry?> ReadAsync(Guid id, CancellationToken cancellationToken);
}
