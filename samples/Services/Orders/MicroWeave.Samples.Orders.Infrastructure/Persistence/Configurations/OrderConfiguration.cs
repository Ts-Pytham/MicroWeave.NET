using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", table => table.HasCheckConstraint("ck_orders_total", "total_amount > 0"));
        builder.HasKey(order => order.Id);
        builder.Property(order => order.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(order => order.CustomerId).HasColumnName("customer_id");
        builder.Property(order => order.Status).HasColumnName("status");
        builder.Property(order => order.RejectionReason).HasColumnName("rejection_reason");
        builder.Property(order => order.RequiresInventoryRelease).HasColumnName("requires_inventory_release");
        builder.Property(order => order.RequiresPaymentCompensation).HasColumnName("requires_payment_compensation");
        builder.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        var total = builder.ComplexProperty(order => order.Total);
        total.Property(value => value.Amount).HasColumnName("total_amount").HasPrecision(18, 2);
        total.Property(value => value.Currency).HasColumnName("total_currency").HasMaxLength(3);
        builder.OwnsMany(order => order.Items, items =>
        {
            items.ToTable("order_items", table =>
            {
                table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0");
                table.HasCheckConstraint("ck_order_items_price", "unit_price_amount > 0");
            });
            items.WithOwner().HasForeignKey("OrderId");
            items.HasKey("OrderId", nameof(OrderItem.ProductId));
            items.Property<Guid>("OrderId").HasColumnName("order_id");
            items.Property(item => item.ProductId).HasColumnName("product_id").ValueGeneratedNever();
            items.Property(item => item.Quantity).HasColumnName("quantity");
            var unitPrice = items.OwnsOne(item => item.UnitPrice);
            unitPrice.Property(value => value.Amount).HasColumnName("unit_price_amount").HasPrecision(18, 2);
            unitPrice.Property(value => value.Currency).HasColumnName("unit_price_currency").HasMaxLength(3);
            items.Navigation(item => item.UnitPrice).IsRequired();
        });
        builder.Navigation(order => order.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
