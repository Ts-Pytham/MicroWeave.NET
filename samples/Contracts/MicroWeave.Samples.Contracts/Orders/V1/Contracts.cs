namespace MicroWeave.Samples.Contracts.Orders.V1;

public sealed record OrderLineV1(Guid ProductId, int Quantity);

public sealed record OrderCreatedV1(Guid OrderId, decimal Total, string Currency, IReadOnlyList<OrderLineV1> Lines);

public sealed record OrderCancellationRequestedV1(Guid OrderId);
