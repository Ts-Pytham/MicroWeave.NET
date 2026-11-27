namespace MicroWeave.Samples.Orders.Infrastructure.Persistence;

internal sealed class OrderWorkflow
{
    public Guid OrderId { get; init; }
    public DateTimeOffset? NextActionUtc { get; set; }
    public DateTimeOffset? TimedOutUtc { get; set; }
    public bool CancellationStarted { get; set; }
    public int CompensationAttempts { get; set; }
}
