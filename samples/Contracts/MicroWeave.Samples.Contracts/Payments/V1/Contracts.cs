namespace MicroWeave.Samples.Contracts.Payments.V1;

public sealed record RegisterPaymentV1(Guid OrderId, decimal Amount, string Currency);

public sealed record PaymentRegistrationEvaluatedV1(Guid OrderId, bool Registered, string? ErrorCode);

public sealed record ProcessPaymentV1(Guid OrderId, decimal Amount, string Currency);

public sealed record PaymentProcessingEvaluatedV1(Guid OrderId, bool Charged, string? ErrorCode);

public sealed record CompensatePaymentV1(Guid OrderId, decimal Amount, string Currency);

public sealed record PaymentCompensationEvaluatedV1(Guid OrderId, bool Compensated, string? ErrorCode);
