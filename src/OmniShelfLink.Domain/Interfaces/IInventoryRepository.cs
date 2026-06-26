namespace OmniShelfLink.Domain.Interfaces;

public interface IInventoryRepository : IRepository<WarehouseInventory>
{
    Task<StockClaimResult> ClaimStockAsync(int storeId, int productId, int qty, CancellationToken ct = default);
    Task<IEnumerable<WarehouseInventory>> GetLowStockItemsAsync(CancellationToken ct = default);
    Task DeductStockAsync(IEnumerable<OrderLineItem> lineItems, CancellationToken ct = default);
}

public record StockClaimResult(bool Success, int BatchId, string Message, int ResultCode);
