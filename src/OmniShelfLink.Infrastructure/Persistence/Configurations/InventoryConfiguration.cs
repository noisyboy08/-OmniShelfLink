using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OmniShelfLink.Domain.Entities;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class InventoryConfiguration : IEntityTypeConfiguration<WarehouseInventory>
{
    public void Configure(EntityTypeBuilder<WarehouseInventory> builder)
    {
        builder.ToTable("WarehouseInventory");
        builder.HasKey(i => i.InventoryId);
        builder.HasIndex(i => i.ProductId).IsUnique().HasDatabaseName("UQ_Inventory_Product");
        builder.Property(i => i.QuantityAvailable)
               .IsConcurrencyToken(); // Optimistic concurrency as safety net

        builder.HasOne(i => i.Product)
               .WithOne(p => p.Inventory)
               .HasForeignKey<WarehouseInventory>(i => i.ProductId);
    }
}
