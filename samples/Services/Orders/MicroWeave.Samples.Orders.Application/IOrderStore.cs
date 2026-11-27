using MicroWeave.Core.Results;
using MicroWeave.Samples.Orders.Application.GetOrder;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Application;

public interface IOrderStore
{
    Task<Result<Guid>> AddAsync(Order order, string requestKey, string fingerprint, CancellationToken cancellationToken);

    Task<GetOrderResponse?> ReadAsync(Guid id, CancellationToken cancellationToken);

    Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> SaveAsync(CancellationToken cancellationToken);
}
