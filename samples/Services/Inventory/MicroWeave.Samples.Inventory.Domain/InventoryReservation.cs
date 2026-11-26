using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Inventory.Domain;

public sealed class InventoryReservation
{
    private readonly List<ReservationItem> _items = [];

    private InventoryReservation(Guid orderId) => OrderId = orderId;

    public Guid OrderId { get; }

    public ReservationStatus Status { get; private set; } = ReservationStatus.Pending;

    public IReadOnlyList<ReservationItem> Items => _items.AsReadOnly();

    public Error? Rejection { get; private set; }

    public static Result<InventoryReservation> Create(Guid orderId)
    {
        if (orderId == Guid.Empty)
        {
            return Result<InventoryReservation>.Failure(new Error("inventory.reservation.order_id", "A reservation requires an order ID.", ErrorKind.Validation));
        }

        return Result<InventoryReservation>.Success(new InventoryReservation(orderId));
    }

    public Result Reserve(IEnumerable<ReservationItem> items, IReadOnlyDictionary<Guid, ProductStock> stock)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(stock);

        if (Status == ReservationStatus.Released)
        {
            return Result.Failure(new Error("inventory.reservation.released", "This order's reservation has already been released.", ErrorKind.Conflict));
        }

        var requested = items.ToArray();
        if (requested.Length == 0 || requested.Any(item => item is null) ||
            requested.Select(item => item.ProductId).Distinct().Count() != requested.Length)
        {
            return Result.Failure(new Error("inventory.reservation.items", "A reservation requires at least one line and distinct products.", ErrorKind.Validation));
        }

        Array.Sort(requested, (left, right) => left.ProductId.CompareTo(right.ProductId));
        if (Status is ReservationStatus.Reserved or ReservationStatus.Rejected)
        {
            if (!Items.SequenceEqual(requested))
            {
                return Result.Failure(new Error("inventory.reservation.request_conflict", "This order already has a reservation with different lines.", ErrorKind.Conflict));
            }

            return Rejection is { } rejection ? Result.Failure(rejection) : Result.Success();
        }

        var affectedStock = FindStock(requested, stock);
        if (!affectedStock.IsSuccess)
        {
            return Reject(requested, affectedStock.Error);
        }

        foreach (var (product, quantity) in affectedStock.Value)
        {
            if (!product.CanReserve(quantity))
            {
                return Reject(requested, new Error("inventory.stock.insufficient", $"There is insufficient stock for product {product.ProductId}.", ErrorKind.RuleViolation));
            }
        }

        foreach (var (product, quantity) in affectedStock.Value)
        {
            product.Reserve(quantity);
        }

        _items.AddRange(requested);
        Status = ReservationStatus.Reserved;
        return Result.Success();
    }

    public Result Release(IReadOnlyDictionary<Guid, ProductStock> stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        if (Status == ReservationStatus.Reserved)
        {
            var affectedStock = FindStock(Items, stock);
            if (!affectedStock.IsSuccess)
            {
                return Result.Failure(affectedStock.Error);
            }

            foreach (var (product, quantity) in affectedStock.Value)
            {
                if (!product.CanRelease(quantity))
                {
                    return Result.Failure(new Error("inventory.stock.release_conflict", $"Recorded stock cannot cover the release for product {product.ProductId}.", ErrorKind.Conflict));
                }
            }

            foreach (var (product, quantity) in affectedStock.Value)
            {
                product.Release(quantity);
            }
        }

        // Persist this state even if release arrives before reserve.
        Status = ReservationStatus.Released;
        return Result.Success();
    }

    private Result Reject(ReservationItem[] items, Error error)
    {
        _items.AddRange(items);
        Rejection = error;
        Status = ReservationStatus.Rejected;
        return Result.Failure(error);
    }

    private static Result<(ProductStock Product, int Quantity)[]> FindStock(
        IReadOnlyList<ReservationItem> items,
        IReadOnlyDictionary<Guid, ProductStock> stock)
    {
        var affectedStock = new (ProductStock Product, int Quantity)[items.Count];
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!stock.TryGetValue(item.ProductId, out var product) || product.ProductId != item.ProductId)
            {
                var error = new Error("inventory.stock.not_found", $"Stock for product {item.ProductId} was not found.", ErrorKind.NotFound);
                return Result<(ProductStock, int)[]>.Failure(error);
            }

            affectedStock[index] = (product, item.Quantity);
        }

        return Result<(ProductStock, int)[]>.Success(affectedStock);
    }
}
