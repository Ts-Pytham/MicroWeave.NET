using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.Application.GetPayment;

public sealed record GetPaymentResponse(
    Guid OrderId,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string? ChargeReference,
    string? RefundReference,
    string? DeclineCode);
