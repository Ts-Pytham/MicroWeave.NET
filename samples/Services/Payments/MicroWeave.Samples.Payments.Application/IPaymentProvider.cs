namespace MicroWeave.Samples.Payments.Application;

public interface IPaymentProvider
{
    Task<ProviderChargeResponse> ChargeAsync(ProviderChargeRequest request, CancellationToken cancellationToken);
    Task<ProviderRefundResponse> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken);
}
