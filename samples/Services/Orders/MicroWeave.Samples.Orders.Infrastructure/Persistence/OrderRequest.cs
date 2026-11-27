namespace MicroWeave.Samples.Orders.Infrastructure.Persistence;

internal sealed record OrderRequest(string Key, string Fingerprint, Guid OrderId);
