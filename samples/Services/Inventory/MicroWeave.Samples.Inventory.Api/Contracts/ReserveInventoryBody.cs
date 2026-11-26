using MicroWeave.Samples.Inventory.Application.ReserveInventory;

public sealed record ReserveInventoryBody(IReadOnlyList<ReserveInventoryLine>? Items);
