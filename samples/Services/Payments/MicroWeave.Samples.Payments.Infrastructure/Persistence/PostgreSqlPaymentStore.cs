using Microsoft.EntityFrameworkCore;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Application;
using MicroWeave.Samples.Payments.Application.GetPayment;
using MicroWeave.Samples.Payments.Domain;
using Npgsql;

namespace MicroWeave.Samples.Payments.Infrastructure.Persistence;

internal sealed class PostgreSqlPaymentStore(PaymentsDbContext database) : IPaymentStore
{
    public async Task<Result> AddAsync(Payment payment, CancellationToken cancellationToken)
    {
        var existing = await FindAsync(payment.OrderId, cancellationToken);
        if (existing is not null)
        {
            return existing.VerifyTerms(payment.Amount, payment.Currency);
        }

        database.Payments.Add(payment);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "pk_payments" })
        {
            database.ChangeTracker.Clear();
            existing = await FindAsync(payment.OrderId, cancellationToken);
            return existing is not null ? existing.VerifyTerms(payment.Amount, payment.Currency)
                : throw new InvalidOperationException("The existing payment could not be loaded.", exception);
        }
    }

    public Task<GetPaymentResponse?> ReadAsync(Guid orderId, CancellationToken cancellationToken) =>
        database.Payments.AsNoTracking().Where(payment => payment.OrderId == orderId)
            .Select(payment => new GetPaymentResponse(
                payment.OrderId, payment.Amount, payment.Currency, payment.Status,
                payment.ChargeReference, payment.RefundReference, payment.DeclineCode))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Payment?> FindAsync(Guid orderId, CancellationToken cancellationToken) =>
        database.Payments.SingleOrDefaultAsync(payment => payment.OrderId == orderId, cancellationToken);

    public async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return Result.Failure(new Error("payments.version.conflict", "The payment changed concurrently. Retry the operation.", ErrorKind.Conflict));
        }
    }
}
