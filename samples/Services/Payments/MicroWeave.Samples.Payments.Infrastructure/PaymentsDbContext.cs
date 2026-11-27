using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.Infrastructure;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    internal DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();

        var payments = model.Entity<Payment>();
        payments.ToTable("payments", table => table.HasCheckConstraint("ck_payments_positive_amount", "amount > 0"));
        payments.HasKey(payment => payment.OrderId).HasName("pk_payments");
        payments.Property(payment => payment.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        payments.Property(payment => payment.Amount).HasColumnName("amount").HasPrecision(18, 2);
        payments.Property(payment => payment.Currency).HasColumnName("currency").HasMaxLength(3);
        payments.Property(payment => payment.Status).HasColumnName("status");
        payments.Property(payment => payment.ChargeReference).HasColumnName("charge_reference").HasMaxLength(256);
        payments.Property(payment => payment.RefundReference).HasColumnName("refund_reference").HasMaxLength(256);
        payments.Property(payment => payment.DeclineCode).HasColumnName("decline_code").HasMaxLength(256);
        payments.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
    }
}
