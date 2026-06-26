using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("Stores");
        builder.HasKey(s => s.StoreId);
        builder.Property(s => s.StoreName).IsRequired().HasMaxLength(200);
        builder.Property(s => s.OwnerName).IsRequired().HasMaxLength(200);
        builder.Property(s => s.PhoneNumber).IsRequired().HasMaxLength(15);
        builder.Property(s => s.Address).IsRequired().HasMaxLength(500);
        builder.Property(s => s.Latitude).HasColumnType("decimal(9,6)");
        builder.Property(s => s.Longitude).HasColumnType("decimal(9,6)");
        builder.Property(s => s.ClusterZone).HasConversion<string>().HasMaxLength(10);

        // Geography column — mapped as raw SQL column, not EF property
        builder.HasIndex(s => s.ClusterZone).HasDatabaseName("IX_Stores_ClusterZone");

        builder.HasMany(s => s.OrderBatches)
               .WithOne(o => o.Store)
               .HasForeignKey(o => o.StoreId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
