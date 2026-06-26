namespace OmniShelfLink.Domain.Interfaces;

public interface IOrderBatchRepository : IRepository<OrderBatch>
{
    Task<OrderBatch?> GetWithDetailsAsync(int batchId, CancellationToken ct = default);
    Task<IEnumerable<OrderBatch>> GetPendingBatchesAsync(CancellationToken ct = default);
    Task<IEnumerable<OrderBatch>> GetBatchesByClusterAsync(ClusterZone zone, CancellationToken ct = default);
}
