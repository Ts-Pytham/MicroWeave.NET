using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    internal DbSet<Order> Orders => Set<Order>();

    internal DbSet<OrderRequest> Requests => Set<OrderRequest>();

    internal DbSet<OrderWorkflow> Workflows => Set<OrderWorkflow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();
        model.ApplyConfigurationsFromAssembly(typeof(OrdersDbContext).Assembly);
    }
}
