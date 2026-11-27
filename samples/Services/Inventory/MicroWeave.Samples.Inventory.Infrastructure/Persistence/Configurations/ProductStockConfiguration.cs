using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MicroWeave.Samples.Inventory.Domain;

namespace MicroWeave.Samples.Inventory.Infrastructure.Persistence.Configurations;

internal sealed class ProductStockConfiguration : IEntityTypeConfiguration<ProductStock>
{
    public void Configure(EntityTypeBuilder<ProductStock> builder)
    {
        builder.ToTable("product_stock", table => table.HasCheckConstraint(
            "ck_product_stock_quantities", "reserved_quantity >= 0 AND reserved_quantity <= on_hand_quantity"));
        builder.HasKey(product => product.ProductId).HasName("pk_product_stock");
        builder.Property(product => product.ProductId).HasColumnName("product_id").ValueGeneratedNever();
        builder.Property(product => product.OnHandQuantity).HasColumnName("on_hand_quantity");
        builder.Property(product => product.ReservedQuantity).HasColumnName("reserved_quantity");
        builder.Ignore(product => product.AvailableQuantity);
    }
}
