namespace MicroWeave.Samples.Orders.Infrastructure;

internal sealed record OrderRequest(string Key, string Fingerprint, Guid OrderId);
