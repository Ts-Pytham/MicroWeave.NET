using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

internal sealed class GetInventoryAvailabilityUseCase(IInventoryAvailability inventory)
    : IUseCase<GetInventoryAvailabilityRequest, Result<GetInventoryAvailabilityResponse>>
{
    public async Task<Result<GetInventoryAvailabilityResponse>> ExecuteAsync(
        GetInventoryAvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ProductId == Guid.Empty)
        {
            return Result<GetInventoryAvailabilityResponse>.Failure(
                new Error("orders.availability.invalid", "A product ID is required.", ErrorKind.Validation));
        }

        var stock = await inventory.ReadAsync(request, cancellationToken);
        return stock is null
            ? Result<GetInventoryAvailabilityResponse>.Failure(
                new Error("orders.availability.not_found", "Stock was not found for this product.", ErrorKind.NotFound))
            : Result<GetInventoryAvailabilityResponse>.Success(stock);
    }
}
