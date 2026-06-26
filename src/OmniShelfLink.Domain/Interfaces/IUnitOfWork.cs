namespace OmniShelfLink.Domain.Interfaces;

public interface IUnitOfWork : IDisposable
{
    IStoreRepository        Stores      { get; }
    IOrderBatchRepository   OrderBatches { get; }
    IInventoryRepository    Inventory   { get; }
    IManifestRepository     Manifests   { get; }
    IRouteRepository        Routes      { get; }

    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
