namespace MicroWeave.Samples.Orders.Application.GetInventoryAvailability;

public sealed class InventoryUnavailableException(Exception cause) : Exception("Inventory is temporarily unavailable.", cause);
