namespace MicroWeave.Core.Application;

public interface IUseCase<in TRequest, TResponse>
    where TRequest : notnull
{
    Task<TResponse> ExecuteAsync(TRequest request, CancellationToken cancellationToken = default);
}
