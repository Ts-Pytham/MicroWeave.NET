using MassTransit;
using MicroWeave.Core.Application;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Contracts.Inventory.V1;
using MicroWeave.Samples.Inventory.Application.ReleaseInventory;

namespace MicroWeave.Samples.Inventory.Infrastructure.Messaging;

internal sealed class ReleaseInventoryConsumer(IUseCase<ReleaseInventoryRequest, Result> useCase)
    : IConsumer<ReleaseInventoryV1>
{
    public async Task Consume(ConsumeContext<ReleaseInventoryV1> context)
    {
        var id = context.Message.OrderId;
        var result = await useCase.ExecuteAsync(new ReleaseInventoryRequest(id), context.CancellationToken);
        await context.Publish(new InventoryReleaseEvaluatedV1(id, result.IsSuccess, result.IsSuccess ? null : result.Error.Code),
            message => message.CorrelationId = id, context.CancellationToken);
    }
}
