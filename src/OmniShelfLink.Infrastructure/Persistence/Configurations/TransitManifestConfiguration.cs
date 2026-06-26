using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OmniShelfLink.Domain.Entities;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class TransitManifestConfiguration : IEntityTypeConfiguration<TransitManifest>
{
    public void Configure(EntityTypeBuilder<TransitManifest> builder)
    {
        builder.ToTable("TransitManifests");
        builder.HasKey(m => m.ManifestId);
        builder.Property(m => m.ClusterZone).HasConversion<string>().HasMaxLength(10);
        builder.Property(m => m.VehicleNumber).HasMaxLength(20);
        builder.Property(m => m.DriverName).HasMaxLength(200);
        builder.Property(m => m.Status).HasMaxLength(20);

        builder.HasMany(m => m.Routes)
               .WithOne(r => r.Manifest)
               .HasForeignKey(r => r.ManifestId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
