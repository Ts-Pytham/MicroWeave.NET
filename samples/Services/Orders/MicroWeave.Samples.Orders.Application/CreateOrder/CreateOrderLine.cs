namespace MicroWeave.Samples.Orders.Application.CreateOrder;

public sealed record CreateOrderLine(Guid ProductId, int Quantity, decimal UnitPrice);
