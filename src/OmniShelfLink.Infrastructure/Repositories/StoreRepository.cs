using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Repositories;

public class StoreRepository : BaseRepository<Store>, IStoreRepository
{
    public StoreRepository(AppDbContext context) : base(context) { }

    public async Task<IEnumerable<Store>> GetActiveStoresByClusterAsync(
        ClusterZone zone, CancellationToken ct = default)
        => await _context.Stores
            .Where(s => s.ClusterZone == zone && s.IsActive)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<Store?> GetStoreWithOrdersAsync(
        int storeId, CancellationToken ct = default)
        => await _context.Stores
            .Include(s => s.OrderBatches)
                .ThenInclude(o => o.LineItems)
                    .ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(s => s.StoreId == storeId, ct);
}
