using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Application.RegisterStock;

internal sealed class RegisterStockUseCase(IInventoryStore store) : IUseCase<RegisterStockRequest, Result>
{
    public async Task<Result> ExecuteAsync(RegisterStockRequest request, CancellationToken cancellationToken = default)
    {
        var stock = ProductStock.Create(request.ProductId, request.Quantity);
        return stock.IsSuccess
            ? await store.AddStockAsync(stock.Value, cancellationToken)
            : Result.Failure(stock.Error);
    }
}
