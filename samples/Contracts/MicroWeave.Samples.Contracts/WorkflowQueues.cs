namespace MicroWeave.Samples.Contracts;

public static class WorkflowQueues
{
    public const string Orders = "orders-workflow-v1";
    public const string ReserveInventory = "inventory-reserve-v1";
    public const string ReleaseInventory = "inventory-release-v1";
    public const string ProcessPayment = "payments-process-v1";
    public const string CompensatePayment = "payments-compensate-v1";
}
