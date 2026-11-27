using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Application;
using MicroWeave.Samples.Inventory.Domain;
using Npgsql;
using MicroWeave.Samples.Inventory.Application.GetStock;

namespace MicroWeave.Samples.Inventory.Infrastructure.Persistence;

internal sealed class PostgreSqlInventoryStore(InventoryDbContext database) : IInventoryStore
{
    public async Task<Result> AddStockAsync(ProductStock stock, CancellationToken cancellationToken)
    {
        database.Stock.Add(stock);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "pk_product_stock" })
        {
            database.ChangeTracker.Clear();
            return Result.Failure(new Error("inventory.stock.exists", "Stock already exists for this product.", ErrorKind.Conflict));
        }
    }

    public Task<GetStockResponse?> ReadStockAsync(Guid productId, CancellationToken cancellationToken) =>
        database.Stock
            .AsNoTracking()
            .Where(product => product.ProductId == productId)
            .Select(product => new GetStockResponse(
                    product.ProductId, product.OnHandQuantity, product.ReservedQuantity,
                    product.OnHandQuantity - product.ReservedQuantity))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Result> ReserveAsync(Guid orderId, IReadOnlyList<ReservationItem> items, CancellationToken cancellationToken) =>
        ChangeReservationAsync(orderId, items, cancellationToken);

    public Task<Result> ReleaseAsync(Guid orderId, CancellationToken cancellationToken) =>
        ChangeReservationAsync(orderId, null, cancellationToken);

    private async Task<Result> ChangeReservationAsync(
        Guid orderId,
        IReadOnlyList<ReservationItem>? requestedItems,
        CancellationToken cancellationToken)
    {
        // The Consumer Outbox owns the transaction when this operation comes from RabbitMQ.
        await using var transaction = database.Database.CurrentTransaction is null
            ? await database.Database.BeginTransactionAsync(cancellationToken)
            : null;

        // Serialize operations for a reservation even before its row exists.
        var lockKey = BinaryPrimitives.ReadInt64LittleEndian(orderId.ToByteArray());
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({lockKey})", cancellationToken);

        var existing = await database.Reservations.SingleOrDefaultAsync(
            reservation => reservation.OrderId == orderId, cancellationToken);
        var reservation = existing ?? InventoryReservation.Create(orderId).Value;
        var productIds = (requestedItems ?? reservation.Items).Select(item => item.ProductId).Distinct().ToArray();
        var stock = await LoadStockForUpdateAsync(productIds, cancellationToken);
        var before = stock.ToDictionary(entry => entry.Key, entry => entry.Value.ReservedQuantity);

        var result = requestedItems is null ? reservation.Release(stock) : reservation.Reserve(requestedItems, stock);

        foreach (var product in stock.Values)
        {
            var delta = product.ReservedQuantity - before[product.ProductId];
            if (delta != 0 && !await UpdateStockAsync(product.ProductId, delta, cancellationToken))
            {
                if (transaction is null)
                {
                    throw new DbUpdateConcurrencyException("Stock changed during a reservation. Roll back the consumer transaction.");
                }

                await transaction.RollbackAsync(cancellationToken);
                database.ChangeTracker.Clear();
                return Result.Failure(new Error("inventory.stock.changed", "Stock changed concurrently. Retry the operation.", ErrorKind.Conflict));
            }
        }

        if (existing is null && reservation.Status != ReservationStatus.Pending)
        {
            database.Reservations.Add(reservation);
        }

        await database.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return result;
    }

    private async Task<Dictionary<Guid, ProductStock>> LoadStockForUpdateAsync(Guid[] productIds, CancellationToken cancellationToken)
    {
        if (productIds.Length == 0)
        {
            return [];
        }

        return await database.Stock.FromSqlInterpolated($"""
            SELECT product_id, on_hand_quantity, reserved_quantity
            FROM product_stock
            WHERE product_id = ANY ({productIds})
            ORDER BY product_id
            FOR UPDATE
            """).AsNoTracking().ToDictionaryAsync(product => product.ProductId, cancellationToken);
    }

    private async Task<bool> UpdateStockAsync(Guid productId, int delta, CancellationToken cancellationToken)
    {
        var stock = database.Stock.Where(product => product.ProductId == productId);
        var eligibleStock = delta > 0
            ? stock.Where(product => product.OnHandQuantity - product.ReservedQuantity >= delta)
            : stock.Where(product => product.ReservedQuantity >= -delta);

        var affected = await eligibleStock.ExecuteUpdateAsync(
            setters => setters.SetProperty(product => product.ReservedQuantity, product => product.ReservedQuantity + delta),
            cancellationToken);
        return affected == 1;
    }
}
