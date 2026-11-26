using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Inventory.Application.GetStock;

internal sealed class GetStockUseCase(IInventoryStore store) : IUseCase<GetStockRequest, Result<GetStockResponse>>
{
    public async Task<Result<GetStockResponse>> ExecuteAsync(GetStockRequest request, CancellationToken cancellationToken = default)
    {
        var stock = await store.ReadStockAsync(request.ProductId, cancellationToken);
        return stock is null
            ? Result<GetStockResponse>.Failure(new Error("inventory.stock.not_found", "Stock was not found.", ErrorKind.NotFound))
            : Result<GetStockResponse>.Success(stock);
    }
}
