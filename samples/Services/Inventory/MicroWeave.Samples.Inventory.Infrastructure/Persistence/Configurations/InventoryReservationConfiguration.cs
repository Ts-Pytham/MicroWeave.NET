using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Infrastructure.Persistence.Configurations;

internal sealed class InventoryReservationConfiguration : IEntityTypeConfiguration<InventoryReservation>
{
    public void Configure(EntityTypeBuilder<InventoryReservation> builder)
    {
        builder.ToTable("inventory_reservations");
        builder.HasKey(reservation => reservation.OrderId);
        builder.Property(reservation => reservation.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        builder.Property(reservation => reservation.Status).HasColumnName("status");
        builder.Property(reservation => reservation.Rejection)
            .HasColumnName("rejection")
            .HasColumnType("jsonb")
            .HasConversion(
                error => JsonSerializer.Serialize(error, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<Error>(json, (JsonSerializerOptions?)null));
        builder.OwnsMany(reservation => reservation.Items, items =>
        {
            items.ToTable("reservation_items", table => table.HasCheckConstraint("ck_reservation_items_quantity", "quantity > 0"));
            items.WithOwner().HasForeignKey("OrderId");
            items.HasKey("OrderId", nameof(ReservationItem.ProductId));
            items.Property<Guid>("OrderId").HasColumnName("order_id");
            items.Property(item => item.ProductId).HasColumnName("product_id").ValueGeneratedNever();
            items.Property(item => item.Quantity).HasColumnName("quantity");
        });
        builder.Navigation(reservation => reservation.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
