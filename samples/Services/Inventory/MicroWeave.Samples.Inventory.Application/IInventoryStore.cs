using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Domain;
using MicroWeave.Samples.Inventory.Application.GetStock;

namespace MicroWeave.Samples.Inventory.Application;

public interface IInventoryStore
{
    Task<Result> AddStockAsync(ProductStock stock, CancellationToken cancellationToken);

    Task<GetStockResponse?> ReadStockAsync(Guid productId, CancellationToken cancellationToken);

    Task<Result> ReserveAsync(Guid orderId, IReadOnlyList<ReservationItem> items, CancellationToken cancellationToken);

    Task<Result> ReleaseAsync(Guid orderId, CancellationToken cancellationToken);
}
