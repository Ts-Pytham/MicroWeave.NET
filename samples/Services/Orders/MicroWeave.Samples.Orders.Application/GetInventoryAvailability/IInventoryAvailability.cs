namespace MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

public interface IInventoryAvailability
{
    Task<GetInventoryAvailabilityResponse?> ReadAsync(GetInventoryAvailabilityRequest request, CancellationToken cancellationToken);
}
