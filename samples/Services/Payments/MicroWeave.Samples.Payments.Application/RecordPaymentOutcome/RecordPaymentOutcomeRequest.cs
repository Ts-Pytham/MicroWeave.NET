namespace MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;

public sealed record RecordPaymentOutcomeRequest(Guid OrderId, PaymentOutcome Outcome, string? Reference);
