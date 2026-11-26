using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Application.GetOrder;

public sealed record GetOrderResponse(
    Guid Id,
    Guid CustomerId,
    decimal Total,
    string Currency,
    OrderStatus Status,
    OrderRejectionReason? RejectionReason,
    bool RequiresInventoryRelease,
    bool RequiresPaymentCompensation);
