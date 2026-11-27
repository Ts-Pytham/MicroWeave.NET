using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Samples.Orders.Domain;
using MicroWeave.Samples.Orders.Infrastructure.Persistence;

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence.Configurations;

internal sealed class OrderWorkflowConfiguration : IEntityTypeConfiguration<OrderWorkflow>
{
    public void Configure(EntityTypeBuilder<OrderWorkflow> builder)
    {
        builder.ToTable("order_workflows");
        builder.HasKey(workflow => workflow.OrderId);
        builder.Property(workflow => workflow.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        builder.Property(workflow => workflow.NextActionUtc).HasColumnName("next_action_utc");
        builder.Property(workflow => workflow.TimedOutUtc).HasColumnName("timed_out_utc");
        builder.Property(workflow => workflow.CancellationStarted).HasColumnName("cancellation_started");
        builder.Property(workflow => workflow.CompensationAttempts).HasColumnName("compensation_attempts");
        builder.HasOne<Order>().WithOne().HasForeignKey<OrderWorkflow>(workflow => workflow.OrderId);
        builder.HasIndex(workflow => workflow.NextActionUtc).HasFilter("next_action_utc IS NOT NULL");
    }
}
