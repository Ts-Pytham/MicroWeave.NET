namespace MicroWeave.Samples.Inventory.Application.ReserveInventory;

public sealed record ReserveInventoryRequest(Guid OrderId, IReadOnlyList<ReserveInventoryLine>? Items);
