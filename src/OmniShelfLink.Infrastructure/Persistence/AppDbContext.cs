using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product>           Products            { get; set; }
    public DbSet<Store>             Stores              { get; set; }
    public DbSet<WarehouseInventory> WarehouseInventory  { get; set; }
    public DbSet<OrderBatch>        OrderBatches        { get; set; }
    public DbSet<OrderLineItem>     OrderLineItems      { get; set; }
    public DbSet<TransitManifest>   TransitManifests    { get; set; }
    public DbSet<DeliveryRoute>     DeliveryRoutes      { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
