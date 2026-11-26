namespace MicroWeave.Samples.Orders.Domain;

public enum OrderStatus
{
    Pending,
    InventoryReserved,
    PaymentPending,
    Confirmed,
    RejectionPending,
    Rejected,
    CancellationPending,
    Cancelled
}
