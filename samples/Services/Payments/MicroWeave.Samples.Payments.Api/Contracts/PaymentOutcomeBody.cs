using MicroWeave.Samples.Payments.Application.RecordPaymentOutcome;

public sealed record PaymentOutcomeBody(PaymentOutcome Outcome, string? Reference);
