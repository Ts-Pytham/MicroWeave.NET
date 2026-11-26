using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Inventory.Domain;

public sealed record ReservationItem
{
    private ReservationItem(Guid productId, int quantity)
    {
        ProductId = productId;
        Quantity = quantity;
    }

    public Guid ProductId { get; }

    public int Quantity { get; }

    public static Result<ReservationItem> Create(Guid productId, int quantity)
    {
        if (productId == Guid.Empty || quantity <= 0)
        {
            return Result<ReservationItem>.Failure(new Error("inventory.item.invalid", "A reservation line requires a product ID and a positive quantity.", ErrorKind.Validation));
        }

        return Result<ReservationItem>.Success(new ReservationItem(productId, quantity));
    }
}
