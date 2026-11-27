namespace MicroWeave.Samples.Contracts.Inventory.V1;

public sealed record InventoryLineV1(Guid ProductId, int Quantity);

public sealed record ReserveInventoryV1(Guid OrderId, IReadOnlyList<InventoryLineV1> Lines);

public sealed record InventoryReservationEvaluatedV1(Guid OrderId, bool Reserved, string? ErrorCode);

public sealed record ReleaseInventoryV1(Guid OrderId);

public sealed record InventoryReleaseEvaluatedV1(Guid OrderId, bool Released, string? ErrorCode);
