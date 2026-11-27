using MassTransit;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Contracts.Inventory.V1;
using MicroWeave.Samples.Inventory.Application.ReserveInventory;

namespace MicroWeave.Samples.Inventory.Infrastructure.Messaging;

internal sealed class ReserveInventoryConsumer(IUseCase<ReserveInventoryRequest, Result> useCase)
    : IConsumer<ReserveInventoryV1>
{
    public async Task Consume(ConsumeContext<ReserveInventoryV1> context)
    {
        var message = context.Message;
        var request = new ReserveInventoryRequest(message.OrderId,
            message.Lines?.Select(line => new ReserveInventoryLine(line.ProductId, line.Quantity)).ToArray());
        var result = await useCase.ExecuteAsync(request, context.CancellationToken);
        await context.Publish(new InventoryReservationEvaluatedV1(message.OrderId, result.IsSuccess,
            result.IsSuccess ? null : result.Error.Code), publish => publish.CorrelationId = context.CorrelationId ?? message.OrderId,
            context.CancellationToken);
    }
}
