using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OmniShelfLink.Domain.Entities;

namespace OmniShelfLink.Infrastructure.Persistence.Configurations;

public class DeliveryRouteConfiguration : IEntityTypeConfiguration<DeliveryRoute>
{
    public void Configure(EntityTypeBuilder<DeliveryRoute> builder)
    {
        builder.ToTable("DeliveryRoutes");
        builder.HasKey(r => r.RouteId);
        builder.Property(r => r.Status).HasMaxLength(20);

        builder.HasOne(r => r.Store)
               .WithMany()
               .HasForeignKey(r => r.StoreId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
