namespace MicroWeave.Samples.Payments.Application;

public sealed record ProviderRefundRequest(Guid OrderId, string ChargeReference);
