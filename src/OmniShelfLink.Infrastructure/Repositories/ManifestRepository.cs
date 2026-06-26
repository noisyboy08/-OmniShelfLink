namespace OmniShelfLink.Infrastructure.Repositories;

public class ManifestRepository : BaseRepository<TransitManifest>, IManifestRepository
{
    public ManifestRepository(AppDbContext context) : base(context) { }

    public async Task<TransitManifest> CreateFromBatchAsync(OrderBatch batch, CancellationToken ct = default)
    {
        var manifest = new TransitManifest
        {
            BatchId     = batch.BatchId,
            ClusterZone = batch.ClusterZone,
            TotalStops  = 1,
            Status      = "CREATED",
            CreatedAt   = DateTime.UtcNow
        };
        await _dbSet.AddAsync(manifest, ct);
        return manifest;
    }

    public async Task<TransitManifest?> GetWithRoutesAsync(int manifestId, CancellationToken ct = default)
        => await _context.TransitManifests
            .Include(m => m.Routes).ThenInclude(r => r.Store)
            .FirstOrDefaultAsync(m => m.ManifestId == manifestId, ct);
}

