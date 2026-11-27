namespace MicroWeave.Samples.Orders.Infrastructure.Workflows;

internal enum OrderWorkflowSignal
{
    Created,
    CancellationRequested,
    InventoryEvaluated,
    PaymentEvaluated,
    InventoryReleaseEvaluated,
    PaymentCompensationEvaluated,
    DeadlineElapsed
}
