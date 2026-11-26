using MicroWeave.Core.Application;
using MicroWeave.Core.Results;

namespace MicroWeave.Samples.Orders.Application.GetOrder;

internal sealed class GetOrderUseCase(IOrderStore store) : IUseCase<GetOrderRequest, Result<GetOrderResponse>>
{
    public async Task<Result<GetOrderResponse>> ExecuteAsync(GetOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await store.ReadAsync(request.Id, cancellationToken);
        return order is null
            ? Result<GetOrderResponse>.Failure(OrderErrors.NotFound)
            : Result<GetOrderResponse>.Success(order);
    }
}
