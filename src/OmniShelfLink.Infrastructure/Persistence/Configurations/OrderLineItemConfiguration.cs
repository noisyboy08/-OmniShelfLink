using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class OrderLineItemConfiguration : IEntityTypeConfiguration<OrderLineItem>
{
    public void Configure(EntityTypeBuilder<OrderLineItem> builder)
    {
        builder.ToTable("OrderLineItems");
        builder.HasKey(l => l.LineItemId);
        builder.Property(l => l.UnitPriceINR).HasColumnType("decimal(10,2)");
        builder.Property(l => l.LineWeightKg).HasColumnType("decimal(10,3)");
        builder.Property(l => l.LineValueINR).HasColumnType("decimal(12,2)");

        builder.HasIndex(l => l.BatchId).HasDatabaseName("IX_OrderLineItems_BatchId");

        builder.HasOne(l => l.Product)
               .WithMany(p => p.LineItems)
               .HasForeignKey(l => l.ProductId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
