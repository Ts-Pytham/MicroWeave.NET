using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;

namespace MicroWeave.Samples.Orders.Infrastructure.Workflows;

internal sealed class OrderWorkflowDeadlineWorker(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<OrderWorkflowDeadlineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var ids = await FindDueOrdersAsync(stoppingToken);
                foreach (var id in ids)
                {
                    await ProcessDeadlineAsync(id, stoppingToken);
                }
            }
            catch (NpgsqlException exception)
            {
                logger.LogWarning(exception, "Could not process order workflow deadlines");
            }
            catch (DbUpdateException exception) when (exception.InnerException is NpgsqlException)
            {
                logger.LogWarning(exception, "Could not save order workflow deadlines");
            }
        }
    }

    private async Task<Guid[]> FindDueOrdersAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        var now = clock.GetUtcNow();
        return await database.Workflows.AsNoTracking()
            .Where(workflow => workflow.NextActionUtc <= now)
            .OrderBy(workflow => workflow.NextActionUtc)
            .ThenBy(workflow => workflow.OrderId)
            .Select(workflow => workflow.OrderId)
            .Take(32)
            .ToArrayAsync(cancellationToken);
    }

    private async Task ProcessDeadlineAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<OrdersDbContext>();
        var coordinator = services.GetRequiredService<OrderWorkflowCoordinator>();
        var sender = services.GetRequiredService<ISendEndpointProvider>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await coordinator.AdvanceAsync(id, OrderWorkflowSignal.DeadlineElapsed, true, sender, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
