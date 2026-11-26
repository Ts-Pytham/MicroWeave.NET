namespace MicroWeave.Samples.Orders.Application.CreateOrder;

public sealed record CreateOrderRequest(Guid CustomerId, string Currency, IReadOnlyList<CreateOrderLine>? Lines, string RequestKey);
