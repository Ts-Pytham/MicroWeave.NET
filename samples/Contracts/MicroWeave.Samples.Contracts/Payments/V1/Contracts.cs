namespace MicroWeave.Samples.Contracts.Payments.V1;

public sealed record RegisterPaymentV1(Guid OrderId, decimal Amount, string Currency);

public sealed record PaymentRegistrationEvaluatedV1(Guid OrderId, bool Registered, string? ErrorCode);
