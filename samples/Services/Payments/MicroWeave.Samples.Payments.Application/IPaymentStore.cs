using MicroWeave.Core.Results;
using MicroWeave.Samples.Payments.Domain;
using MicroWeave.Samples.Payments.Application.GetPayment;

namespace MicroWeave.Samples.Payments.Application;

public interface IPaymentStore
{
    Task<Result> AddAsync(Payment payment, CancellationToken cancellationToken);

    Task<GetPaymentResponse?> ReadAsync(Guid orderId, CancellationToken cancellationToken);

    Task<Payment?> FindAsync(Guid orderId, CancellationToken cancellationToken);

    Task<Result> SaveAsync(CancellationToken cancellationToken);
}
