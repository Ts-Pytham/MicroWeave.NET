namespace MicroWeave.Samples.Inventory.Application.GetStock;

public sealed record GetStockResponse(Guid ProductId, int OnHandQuantity, int ReservedQuantity, int AvailableQuantity);
