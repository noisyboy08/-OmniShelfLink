using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OmniShelfLink.Domain.Entities;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.ProductId);
        builder.Property(p => p.ProductName).IsRequired().HasMaxLength(200);
        builder.Property(p => p.SKU).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => p.SKU).IsUnique().HasDatabaseName("UQ_Products_SKU");
        builder.Property(p => p.UnitWeightKg).HasColumnType("decimal(8,3)");
        builder.Property(p => p.UnitPriceINR).HasColumnType("decimal(10,2)");
        builder.Property(p => p.Category).IsRequired().HasMaxLength(100);
    }
}
