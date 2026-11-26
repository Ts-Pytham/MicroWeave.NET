using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Orders.Application.GetOrder;

namespace MicroWeave.Samples.Orders.Application.CancelOrder;

internal sealed class CancelOrderUseCase(IOrderStore store) : IUseCase<CancelOrderRequest, Result>
{
    public async Task<Result> ExecuteAsync(CancelOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await store.FindAsync(request.Id, cancellationToken);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound);
        }

        var result = order.RequestCancellation();
        return result.IsSuccess ? await store.SaveAsync(cancellationToken) : result;
    }
}
