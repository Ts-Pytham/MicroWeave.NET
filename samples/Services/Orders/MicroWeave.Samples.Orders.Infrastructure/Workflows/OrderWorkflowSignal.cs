namespace MicroWeave.Samples.Orders.Infrastructure;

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
