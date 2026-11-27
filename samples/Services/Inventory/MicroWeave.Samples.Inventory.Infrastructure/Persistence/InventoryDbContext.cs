using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Core.Results;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Infrastructure;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    internal DbSet<ProductStock> Stock => Set<ProductStock>();

    internal DbSet<InventoryReservation> Reservations => Set<InventoryReservation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();

        var stock = model.Entity<ProductStock>();
        stock.ToTable("product_stock", table => table.HasCheckConstraint(
            "ck_product_stock_quantities", "reserved_quantity >= 0 AND reserved_quantity <= on_hand_quantity"));
        stock.HasKey(product => product.ProductId).HasName("pk_product_stock");
        stock.Property(product => product.ProductId).HasColumnName("product_id").ValueGeneratedNever();
        stock.Property(product => product.OnHandQuantity).HasColumnName("on_hand_quantity");
        stock.Property(product => product.ReservedQuantity).HasColumnName("reserved_quantity");
        stock.Ignore(product => product.AvailableQuantity);

        var reservations = model.Entity<InventoryReservation>();
        reservations.ToTable("inventory_reservations");
        reservations.HasKey(reservation => reservation.OrderId);
        reservations.Property(reservation => reservation.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        reservations.Property(reservation => reservation.Status).HasColumnName("status");
        reservations.Property(reservation => reservation.Rejection)
            .HasColumnName("rejection")
            .HasColumnType("jsonb")
            .HasConversion(
                error => JsonSerializer.Serialize(error, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<Error>(json, (JsonSerializerOptions?)null));
        reservations.OwnsMany(reservation => reservation.Items, items =>
        {
            items.ToTable("reservation_items", table => table.HasCheckConstraint("ck_reservation_items_quantity", "quantity > 0"));
            items.WithOwner().HasForeignKey("OrderId");
            items.HasKey("OrderId", nameof(ReservationItem.ProductId));
            items.Property<Guid>("OrderId").HasColumnName("order_id");
            items.Property(item => item.ProductId).HasColumnName("product_id").ValueGeneratedNever();
            items.Property(item => item.Quantity).HasColumnName("quantity");
        });
        reservations.Navigation(reservation => reservation.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
