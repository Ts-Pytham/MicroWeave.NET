using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Infrastructure.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    internal DbSet<ProductStock> Stock => Set<ProductStock>();

    internal DbSet<InventoryReservation> Reservations => Set<InventoryReservation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();
        model.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
