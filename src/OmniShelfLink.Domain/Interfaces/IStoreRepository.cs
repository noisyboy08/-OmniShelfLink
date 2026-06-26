namespace OmniShelfLink.Domain.Interfaces;

public interface IStoreRepository : IRepository<Store>
{
    Task<IEnumerable<Store>> GetActiveStoresByClusterAsync(ClusterZone zone, CancellationToken ct = default);
    Task<Store?> GetStoreWithOrdersAsync(int storeId, CancellationToken ct = default);
}
