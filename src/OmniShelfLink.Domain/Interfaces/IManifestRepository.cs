namespace OmniShelfLink.Domain.Interfaces;

public interface IManifestRepository : IRepository<TransitManifest>
{
    Task<TransitManifest> CreateFromBatchAsync(OrderBatch batch, CancellationToken ct = default);
    Task<TransitManifest?> GetWithRoutesAsync(int manifestId, CancellationToken ct = default);
}
