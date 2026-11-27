namespace MicroWeave.Samples.Orders.Infrastructure.Workflows;

public sealed class OrderWorkflowOptions
{
    public TimeSpan StepTimeout { get; set; } = TimeSpan.FromSeconds(45);
    public TimeSpan CompensationInterval { get; set; } = TimeSpan.FromSeconds(15);
}
