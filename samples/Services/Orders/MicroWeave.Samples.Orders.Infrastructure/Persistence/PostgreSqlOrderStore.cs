using Microsoft.EntityFrameworkCore;
using MicroWeave.Core.Results;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Contracts.Orders.V1;
using MicroWeave.Samples.Orders.Application;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Domain;
using Npgsql;

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence;

internal sealed class PostgreSqlOrderStore(OrdersDbContext database, IIntegrationEventPublisher publisher) : IOrderStore
{
    public async Task<Result<Guid>> AddAsync(Order order, string requestKey, string fingerprint, CancellationToken cancellationToken)
    {
        var previous = await ReadRequestAsync(requestKey, cancellationToken);
        if (previous is not null)
        {
            return Replay(previous, fingerprint);
        }

        database.Orders.Add(order);
        database.Requests.Add(new OrderRequest(requestKey, fingerprint, order.Id));
        await publisher.PublishAsync(new OrderCreatedV1(order.Id, order.Total.Amount, order.Total.Currency,
            order.Items.Select(item => new OrderLineV1(item.ProductId, item.Quantity)).ToArray()),
            order.Id, cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result<Guid>.Success(order.Id);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "pk_order_requests" })
        {
            // SaveChanges rolls back both inserts before a retry looks up the winning request.
            database.ChangeTracker.Clear();
            previous = await ReadRequestAsync(requestKey, cancellationToken);
            return previous is not null ? Replay(previous, fingerprint) : throw new InvalidOperationException(
                "An idempotency key collided with a request that could not be loaded.", exception);
        }
    }

    public Task<GetOrderResponse?> ReadAsync(Guid id, CancellationToken cancellationToken) =>
        database.Orders.AsNoTracking().Where(order => order.Id == id)
            .Select(order => new GetOrderResponse(
                order.Id, order.CustomerId, order.Total.Amount, order.Total.Currency, order.Status,
                order.RejectionReason, order.RequiresInventoryRelease, order.RequiresPaymentCompensation))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Orders.SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    public async Task<Result> SaveAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in database.ChangeTracker.Entries<Order>())
        {
            if (entry.Entity.Status == OrderStatus.CancellationPending &&
                entry.Property(order => order.Status).OriginalValue != OrderStatus.CancellationPending)
            {
                await publisher.PublishAsync(new OrderCancellationRequestedV1(entry.Entity.Id), entry.Entity.Id, cancellationToken);
            }
        }

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            database.ChangeTracker.Clear();
            return Result.Failure(new Error("orders.version.conflict", "The order changed concurrently. Retry the operation.", ErrorKind.Conflict));
        }
    }

    private Task<OrderRequest?> ReadRequestAsync(string key, CancellationToken cancellationToken) =>
        database.Requests.AsNoTracking().SingleOrDefaultAsync(request => request.Key == key, cancellationToken);

    private static Result<Guid> Replay(OrderRequest previous, string fingerprint) =>
        previous.Fingerprint == fingerprint
            ? Result<Guid>.Success(previous.OrderId)
            : Result<Guid>.Failure(new Error("orders.request.key_conflict", "The idempotency key was used with a different request.", ErrorKind.Conflict));
}
