using Microsoft.EntityFrameworkCore.Storage;

namespace OmniShelfLink.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private IDbContextTransaction? _transaction;

    public IStoreRepository         Stores          { get; }
    public IOrderBatchRepository    OrderBatches    { get; }
    public IInventoryRepository     Inventory       { get; }
    public IManifestRepository      Manifests       { get; }
    public IRouteRepository         Routes          { get; }

    public UnitOfWork(
        AppDbContext            context,
        IStoreRepository        stores,
        IOrderBatchRepository   orderBatches,
        IInventoryRepository    inventory,
        IManifestRepository     manifests,
        IRouteRepository        routes)
    {
        _context     = context;
        Stores       = stores;
        OrderBatches = orderBatches;
        Inventory    = inventory;
        Manifests    = manifests;
        Routes       = routes;
    }

    public async Task BeginTransactionAsync(CancellationToken ct = default)
        => _transaction = await _context.Database.BeginTransactionAsync(ct);

    public async Task CommitAsync(CancellationToken ct = default)
    {
        await _context.SaveChangesAsync(ct);
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _context.SaveChangesAsync(ct);

    public void Dispose()
    {
        _transaction?.Dispose();
        _context.Dispose();
    }
}
