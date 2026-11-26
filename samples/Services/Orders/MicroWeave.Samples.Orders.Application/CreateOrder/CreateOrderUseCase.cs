using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Application.CreateOrder;

internal sealed class CreateOrderUseCase(IOrderStore store, IValidator<CreateOrderRequest> validator)
    : IUseCase<CreateOrderRequest, Result<CreateOrderResponse>>
{
    public async Task<Result<CreateOrderResponse>> ExecuteAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<CreateOrderResponse>.Failure(new Error("orders.request.invalid", validation.Errors[0].ErrorMessage, ErrorKind.Validation));
        }

        var items = new List<OrderItem>(request.Lines!.Count);
        foreach (var line in request.Lines)
        {
            var money = Money.Create(line.UnitPrice, request.Currency);
            if (!money.IsSuccess)
            {
                return Result<CreateOrderResponse>.Failure(money.Error);
            }

            var item = OrderItem.Create(line.ProductId, line.Quantity, money.Value);
            if (!item.IsSuccess)
            {
                return Result<CreateOrderResponse>.Failure(item.Error);
            }

            items.Add(item.Value);
        }

        var order = Order.Create(Guid.NewGuid(), request.CustomerId, items);
        if (!order.IsSuccess)
        {
            return Result<CreateOrderResponse>.Failure(order.Error);
        }

        var canonicalRequest = new
        {
            request.CustomerId,
            request.Currency,
            Lines = items.OrderBy(item => item.ProductId).Select(item => new
            {
                item.ProductId,
                item.Quantity,
                UnitPrice = item.UnitPrice.Amount.ToString("F2", CultureInfo.InvariantCulture)
            })
        };

        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonicalRequest)));
        var saved = await store.AddAsync(order.Value, request.RequestKey, fingerprint, cancellationToken);
        return saved.IsSuccess
            ? Result<CreateOrderResponse>.Success(new CreateOrderResponse(saved.Value))
            : Result<CreateOrderResponse>.Failure(saved.Error);
    }
}
