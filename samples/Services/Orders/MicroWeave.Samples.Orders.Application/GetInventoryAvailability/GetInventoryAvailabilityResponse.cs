namespace MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

public sealed record GetInventoryAvailabilityResponse(Guid ProductId, int AvailableQuantity);
