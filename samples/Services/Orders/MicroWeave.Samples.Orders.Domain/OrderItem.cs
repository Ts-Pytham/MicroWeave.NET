using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Domain;

public sealed record OrderItem
{
    private OrderItem()
    {
    }

    private OrderItem(Guid productId, int quantity, Money unitPrice)
    {
        ProductId = productId;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public Guid ProductId { get; private set; }

    public int Quantity { get; private set; }

    public Money UnitPrice { get; private set; } = null!;

    public static Result<OrderItem> Create(Guid productId, int quantity, Money unitPrice)
    {
        if (productId == Guid.Empty || quantity <= 0 || unitPrice is null)
        {
            return Result<OrderItem>.Failure(new Error("orders.item.invalid", "A line requires a product, a positive quantity, and a unit price.", ErrorKind.Validation));
        }

        return Result<OrderItem>.Success(new OrderItem(productId, quantity, unitPrice));
    }
}
