using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace OmniShelfLink.Infrastructure.Repositories;

public class InventoryRepository : BaseRepository<WarehouseInventory>, IInventoryRepository
{
    private readonly string _connectionString;

    public InventoryRepository(AppDbContext context, IConfiguration config)
        : base(context)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")!;
    }

    public async Task<StockClaimResult> ClaimStockAsync(
        int storeId, int productId, int qty, CancellationToken ct = default)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        var parameters = new DynamicParameters();
        parameters.Add("@StoreId",      storeId,    System.Data.DbType.Int32);
        parameters.Add("@ProductId",    productId,  System.Data.DbType.Int32);
        parameters.Add("@RequestedQty", qty,        System.Data.DbType.Int32);
        parameters.Add("@BatchId",      dbType: System.Data.DbType.Int32,
                        direction: System.Data.ParameterDirection.Output);
        parameters.Add("@ResultCode",   dbType: System.Data.DbType.Int32,
                        direction: System.Data.ParameterDirection.Output);
        parameters.Add("@ResultMessage", dbType: System.Data.DbType.String, size: 500,
                        direction: System.Data.ParameterDirection.Output);

        await conn.ExecuteAsync(
            "ClaimInventoryStock",
            parameters,
            commandType: System.Data.CommandType.StoredProcedure);

        int resultCode    = parameters.Get<int>("@ResultCode");
        string message    = parameters.Get<string>("@ResultMessage");
        int batchId       = resultCode == 0 ? parameters.Get<int>("@BatchId") : 0;

        return new StockClaimResult(resultCode == 0, batchId, message, resultCode);
    }

    public async Task<IEnumerable<WarehouseInventory>> GetLowStockItemsAsync(CancellationToken ct = default)
        => await _context.WarehouseInventory
            .Include(i => i.Product)
            .Where(i => i.QuantityAvailable <= i.ReorderThreshold)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task DeductStockAsync(IEnumerable<OrderLineItem> lineItems, CancellationToken ct = default)
    {
        foreach (var item in lineItems)
        {
            var inventory = await _dbSet
                .Where(i => i.ProductId == item.ProductId)
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException($"Inventory not found for ProductId {item.ProductId}");

            if (inventory.QuantityAvailable < item.RequestedQty)
                throw new InsufficientStockException(
                    item.ProductId, inventory.QuantityAvailable, item.RequestedQty);

            inventory.QuantityAvailable -= item.RequestedQty;
            inventory.UpdatedAt          = DateTime.UtcNow;
        }
    }
}
