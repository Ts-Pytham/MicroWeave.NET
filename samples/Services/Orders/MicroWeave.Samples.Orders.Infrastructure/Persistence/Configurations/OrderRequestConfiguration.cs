using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence.Configurations;

internal sealed class OrderRequestConfiguration : IEntityTypeConfiguration<OrderRequest>
{
    public void Configure(EntityTypeBuilder<OrderRequest> builder)
    {
        builder.ToTable("order_requests");
        builder.HasKey(request => request.Key).HasName("pk_order_requests");
        builder.Property(request => request.Key).HasColumnName("request_key").HasMaxLength(128);
        builder.Property(request => request.Fingerprint).HasColumnName("fingerprint").HasMaxLength(64);
        builder.Property(request => request.OrderId).HasColumnName("order_id");
        builder.HasOne<Order>().WithOne().HasForeignKey<OrderRequest>(request => request.OrderId);
    }
}
