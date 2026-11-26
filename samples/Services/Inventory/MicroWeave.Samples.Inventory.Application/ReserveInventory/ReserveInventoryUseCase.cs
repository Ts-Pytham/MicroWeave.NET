using FluentValidation;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Application.ReserveInventory;

internal sealed class ReserveInventoryUseCase(IInventoryStore store, IValidator<ReserveInventoryRequest> validator)
    : IUseCase<ReserveInventoryRequest, Result>
{
    public async Task<Result> ExecuteAsync(ReserveInventoryRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result.Failure(new Error("inventory.request.invalid", validation.Errors[0].ErrorMessage, ErrorKind.Validation));
        }

        var items = new List<ReservationItem>(request.Items!.Count);
        foreach (var line in request.Items)
        {
            var item = ReservationItem.Create(line.ProductId, line.Quantity);
            if (!item.IsSuccess)
            {
                return Result.Failure(item.Error);
            }

            items.Add(item.Value);
        }

        return await store.ReserveAsync(request.OrderId, items, cancellationToken);
    }
}
