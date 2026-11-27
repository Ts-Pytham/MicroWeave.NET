using MicroWeave.Samples.Payments.Application;

namespace MicroWeave.Samples.Payments.Infrastructure.Providers;

internal sealed class SimulatedPaymentProvider : IPaymentProvider
{
    public async Task<ProviderChargeResponse> ChargeAsync(ProviderChargeRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount == 19m)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        }
        else if (request.Amount == 23m)
        {
            await Task.Delay(TimeSpan.FromSeconds(12), cancellationToken);
        }

        if (request.Amount == 17m && request.Attempt == 1)
        {
            throw new TimeoutException("Simulated transient charge failure.");
        }

        return new ProviderChargeResponse(request.Amount == 13m ? null : $"sim-charge-{request.OrderId:N}");
    }

    public Task<ProviderRefundResponse> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new ProviderRefundResponse($"sim-refund-{request.OrderId:N}"));
    }
}
