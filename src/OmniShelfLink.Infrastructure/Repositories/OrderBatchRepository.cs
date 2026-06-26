namespace OmniShelfLink.Infrastructure.Repositories;

public class OrderBatchRepository : BaseRepository<OrderBatch>, IOrderBatchRepository
{
    public OrderBatchRepository(AppDbContext context) : base(context) { }

    public async Task<OrderBatch?> GetWithDetailsAsync(int batchId, CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Include(o => o.LineItems).ThenInclude(l => l.Product)
            .Include(o => o.Manifest).ThenInclude(m => m!.Routes)
            .FirstOrDefaultAsync(o => o.BatchId == batchId, ct);

    public async Task<IEnumerable<OrderBatch>> GetPendingBatchesAsync(CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Include(o => o.LineItems)
            .Where(o => o.Status == OrderStatus.Pending)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<IEnumerable<OrderBatch>> GetBatchesByClusterAsync(
        ClusterZone zone, CancellationToken ct = default)
        => await _context.OrderBatches
            .Include(o => o.Store)
            .Where(o => o.ClusterZone == zone && o.Status == OrderStatus.Pending)
            .AsNoTracking()
            .ToListAsync(ct);
}
