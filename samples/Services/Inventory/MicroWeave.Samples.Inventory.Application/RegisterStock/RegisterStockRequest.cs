namespace MicroWeave.Samples.Inventory.Application.RegisterStock;

public sealed record RegisterStockRequest(Guid ProductId, int Quantity);
