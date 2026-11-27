namespace MicroWeave.Samples.Payments.Application;

public sealed record ProviderChargeRequest(Guid OrderId, decimal Amount, string Currency, int Attempt);
