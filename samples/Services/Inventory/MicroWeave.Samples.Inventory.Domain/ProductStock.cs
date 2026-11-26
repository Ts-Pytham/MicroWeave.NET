using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Inventory.Domain;

public sealed class ProductStock
{
    private ProductStock(Guid productId, int onHandQuantity)
    {
        ProductId = productId;
        OnHandQuantity = onHandQuantity;
    }

    public Guid ProductId { get; }

    public int OnHandQuantity { get; private set; }

    public int ReservedQuantity { get; private set; }

    public int AvailableQuantity => OnHandQuantity - ReservedQuantity;

    public static Result<ProductStock> Create(Guid productId, int onHandQuantity)
    {
        if (productId == Guid.Empty || onHandQuantity < 0)
        {
            return Result<ProductStock>.Failure(new Error("inventory.stock.invalid", "Stock requires a product ID and a non-negative quantity.", ErrorKind.Validation));
        }

        return Result<ProductStock>.Success(new ProductStock(productId, onHandQuantity));
    }

    public Result Restock(int quantity)
    {
        if (quantity <= 0 || quantity > int.MaxValue - OnHandQuantity)
        {
            return Result.Failure(new Error("inventory.stock.restock_quantity", "Restock quantity must be positive and keep total stock in range.", ErrorKind.Validation));
        }

        OnHandQuantity += quantity;
        return Result.Success();
    }

    internal bool CanReserve(int quantity) => quantity > 0 && quantity <= AvailableQuantity;

    internal bool CanRelease(int quantity) => quantity > 0 && quantity <= ReservedQuantity;

    internal void Reserve(int quantity)
    {
        if (!CanReserve(quantity))
        {
            throw new InvalidOperationException("The requested quantity exceeds the available stock or is not positive.");
        }

        ReservedQuantity += quantity;
    }

    internal void Release(int quantity)
    {
        if (!CanRelease(quantity))
        {
            throw new InvalidOperationException("The requested quantity exceeds the reserved stock or is not positive.");
        }

        ReservedQuantity -= quantity;
    }
}
