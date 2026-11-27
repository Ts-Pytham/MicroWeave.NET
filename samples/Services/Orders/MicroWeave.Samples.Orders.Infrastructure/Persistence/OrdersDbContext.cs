using Microsoft.EntityFrameworkCore;
using MicroWeave.Messaging.MassTransit;
using MicroWeave.Samples.Orders.Domain;

namespace MicroWeave.Samples.Orders.Infrastructure;

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    internal DbSet<Order> Orders => Set<Order>();

    internal DbSet<OrderRequest> Requests => Set<OrderRequest>();

    internal DbSet<OrderWorkflow> Workflows => Set<OrderWorkflow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.AddMessagingOutbox();

        var workflows = model.Entity<OrderWorkflow>();
        workflows.ToTable("order_workflows");
        workflows.HasKey(workflow => workflow.OrderId);
        workflows.Property(workflow => workflow.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        workflows.Property(workflow => workflow.NextActionUtc).HasColumnName("next_action_utc");
        workflows.Property(workflow => workflow.TimedOutUtc).HasColumnName("timed_out_utc");
        workflows.Property(workflow => workflow.CancellationStarted).HasColumnName("cancellation_started");
        workflows.Property(workflow => workflow.CompensationAttempts).HasColumnName("compensation_attempts");
        workflows.HasOne<Order>().WithOne().HasForeignKey<OrderWorkflow>(workflow => workflow.OrderId);
        workflows.HasIndex(workflow => workflow.NextActionUtc).HasFilter("next_action_utc IS NOT NULL");

        var orders = model.Entity<Order>();
        orders.ToTable("orders", table => table.HasCheckConstraint("ck_orders_total", "total_amount > 0"));
        orders.HasKey(order => order.Id);
        orders.Property(order => order.Id).HasColumnName("id").ValueGeneratedNever();
        orders.Property(order => order.CustomerId).HasColumnName("customer_id");
        orders.Property(order => order.Status).HasColumnName("status");
        orders.Property(order => order.RejectionReason).HasColumnName("rejection_reason");
        orders.Property(order => order.RequiresInventoryRelease).HasColumnName("requires_inventory_release");
        orders.Property(order => order.RequiresPaymentCompensation).HasColumnName("requires_payment_compensation");
        orders.Property<uint>("Version").HasColumnName("xmin").IsRowVersion();
        var total = orders.ComplexProperty(order => order.Total);
        total.Property(value => value.Amount).HasColumnName("total_amount").HasPrecision(18, 2);
        total.Property(value => value.Currency).HasColumnName("total_currency").HasMaxLength(3);
        orders.OwnsMany(order => order.Items, items =>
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
        orders.Navigation(order => order.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);

        var requests = model.Entity<OrderRequest>();
        requests.ToTable("order_requests");
        requests.HasKey(request => request.Key).HasName("pk_order_requests");
        requests.Property(request => request.Key).HasColumnName("request_key").HasMaxLength(128);
        requests.Property(request => request.Fingerprint).HasColumnName("fingerprint").HasMaxLength(64);
        requests.Property(request => request.OrderId).HasColumnName("order_id");
        requests.HasOne<Order>().WithOne().HasForeignKey<OrderRequest>(request => request.OrderId);
    }
}
