using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.Infrastructure.Persistence;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    internal DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();
        model.ApplyConfigurationsFromAssembly(typeof(PaymentsDbContext).Assembly);
    }
}
