using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OmniShelfLink.Domain.Entities;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class OrderBatchConfiguration : IEntityTypeConfiguration<OrderBatch>
{
    public void Configure(EntityTypeBuilder<OrderBatch> builder)
    {
        builder.ToTable("OrderBatches");
        builder.HasKey(o => o.BatchId);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.ClusterZone).HasConversion<string>().HasMaxLength(10);
        builder.Property(o => o.TotalWeightKg).HasColumnType("decimal(10,3)");
        builder.Property(o => o.TotalValueINR).HasColumnType("decimal(12,2)");

        builder.HasIndex(o => o.Status).HasDatabaseName("IX_OrderBatches_Status");

        builder.HasMany(o => o.LineItems)
               .WithOne(l => l.Batch)
               .HasForeignKey(l => l.BatchId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(o => o.Manifest)
               .WithOne(m => m.Batch)
               .HasForeignKey<TransitManifest>(m => m.BatchId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
