using MicroWeave.Samples.Orders.Application.CreateOrder;

public sealed record CreateOrderBody(Guid CustomerId, string Currency, IReadOnlyList<CreateOrderLine>? Lines);
