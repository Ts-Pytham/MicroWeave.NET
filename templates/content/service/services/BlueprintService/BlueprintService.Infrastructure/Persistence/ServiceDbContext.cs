using BlueprintService.Domain;
using MicroWeave.Messaging.MassTransit;
using Microsoft.EntityFrameworkCore;

namespace BlueprintService.Infrastructure.Persistence;

public sealed class ServiceDbContext(DbContextOptions<ServiceDbContext> options) : DbContext(options)
{
    internal DbSet<Entry> Entries => Set<Entry>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfigurationsFromAssembly(typeof(ServiceDbContext).Assembly);
        model.AddMessagingOutbox();
    }
}
