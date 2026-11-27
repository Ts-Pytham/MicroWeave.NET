using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Samples.Payments.Domain;

namespace MicroWeave.Samples.Payments.Infrastructure.Persistence.Configurations;

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table => table.HasCheckConstraint("ck_payments_positive_amount", "amount > 0"));
        builder.HasKey(payment => payment.OrderId).HasName("pk_payments");
        builder.Property(payment => payment.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        builder.Property(payment => payment.Amount).HasColumnName("amount").HasPrecision(18, 2);
        builder.Property(payment => payment.Currency).HasColumnName("currency").HasMaxLength(3);
        builder.Property(payment => payment.Status).HasColumnName("status");
        builder.Property(payment => payment.ChargeReference).HasColumnName("charge_reference").HasMaxLength(256);
        builder.Property(payment => payment.RefundReference).HasColumnName("refund_reference").HasMaxLength(256);
        builder.Property(payment => payment.DeclineCode).HasColumnName("decline_code").HasMaxLength(256);
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
    }
}
