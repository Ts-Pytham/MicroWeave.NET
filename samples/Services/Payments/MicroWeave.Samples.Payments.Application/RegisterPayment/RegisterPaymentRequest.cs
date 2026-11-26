namespace MicroWeave.Samples.Payments.Application.RegisterPayment;

public sealed record RegisterPaymentRequest(Guid OrderId, decimal Amount, string Currency);
