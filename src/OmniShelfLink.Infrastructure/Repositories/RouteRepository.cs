namespace OmniShelfLink.Infrastructure.Repositories;

public class RouteRepository : BaseRepository<DeliveryRoute>, IRouteRepository
{
    public RouteRepository(AppDbContext context) : base(context) { }

    public async Task AssignClusterRoutesAsync(
        int manifestId, ClusterZone zone, CancellationToken ct = default)
    {
        var pendingStores = await _context.Stores
            .Where(s => s.ClusterZone == zone && s.IsActive)
            .OrderBy(s => s.StoreId)
            .ToListAsync(ct);

        int seq = 1;
        foreach (var store in pendingStores)
        {
            await _dbSet.AddAsync(new DeliveryRoute
            {
                ManifestId   = manifestId,
                StoreId      = store.StoreId,
                StopSequence = seq++,
                Status       = "PENDING"
            }, ct);
        }
    }

    public async Task<IEnumerable<ClusterSummary>> GetClusterSummaryAsync(CancellationToken ct = default)
        => await _context.OrderBatches
            .Where(o => o.Status == OrderStatus.Pending)
            .GroupBy(o => o.ClusterZone)
            .Select(g => new ClusterSummary(
                g.Key,
                g.Select(o => o.StoreId).Distinct().Count(),
                g.Count(),
                g.Sum(o => o.TotalWeightKg),
                g.Sum(o => o.TotalValueINR)
            ))
            .ToListAsync(ct);
}
