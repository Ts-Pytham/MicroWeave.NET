using BlueprintService.Application;
using BlueprintService.Domain;
using MicroWeave.Core.Results;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BlueprintService.Infrastructure.Persistence;

internal sealed class PostgreSqlEntryStore(ServiceDbContext database) : IEntryStore
{
    public Task<Entry?> ReadAsync(Guid id, CancellationToken cancellationToken) =>
        database.Entries.AsNoTracking().SingleOrDefaultAsync(entry => entry.Id == id, cancellationToken);

    public async Task<Result> PutAsync(Entry entry, CancellationToken cancellationToken)
    {
        var existing = await ReadAsync(entry.Id, cancellationToken);
        if (existing is not null)
        {
            return Match(existing, entry);
        }

        database.Entries.Add(entry);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_entries" })
        {
            database.Entry(entry).State = EntityState.Detached;
            existing = await ReadAsync(entry.Id, cancellationToken);
            return existing is null ? throw new InvalidOperationException("Conflicting entry was not found.", exception)
                : Match(existing, entry);
        }
    }

    private static Result Match(Entry existing, Entry requested) => existing.Value == requested.Value
        ? Result.Success()
        : Result.Failure(new Error("entries.conflict", "This entry ID already has a different value.", ErrorKind.Conflict));
}
