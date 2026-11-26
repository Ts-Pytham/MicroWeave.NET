using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Inventory.Application.ReleaseInventory;

internal sealed class ReleaseInventoryUseCase(IInventoryStore store) : IUseCase<ReleaseInventoryRequest, Result>
{
    public Task<Result> ExecuteAsync(ReleaseInventoryRequest request, CancellationToken cancellationToken = default)
    {
        return request.OrderId == Guid.Empty
            ? Task.FromResult(Result.Failure(new Error("inventory.reservation.order_id", "A reservation requires an order ID.", ErrorKind.Validation)))
            : store.ReleaseAsync(request.OrderId, cancellationToken);
    }
}
