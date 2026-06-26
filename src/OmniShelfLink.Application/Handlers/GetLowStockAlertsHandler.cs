namespace OmniShelfLink.Application.Handlers;

public class GetLowStockAlertsHandler
{
    private readonly IInventoryRepository _inventory;

    public GetLowStockAlertsHandler(IInventoryRepository inventory)
        => _inventory = inventory;

    public async Task<IEnumerable<StockAlertDto>> HandleAsync(
        GetLowStockAlertsQuery query, CancellationToken ct = default)
    {
        var lowStockItems = await _inventory.GetLowStockItemsAsync(ct);

        return lowStockItems.Select(i =>
        {
            double ratio = i.ReorderThreshold > 0
                ? (double)i.QuantityAvailable / i.ReorderThreshold
                : 1.0;

            string alertLevel = ratio < 0.2 ? "CRITICAL"
                              : ratio < 0.5 ? "WARNING"
                              : "OK";

            return new StockAlertDto(
                ProductId:          i.ProductId,
                ProductName:        i.Product?.ProductName ?? "Unknown",
                SKU:                i.Product?.SKU ?? string.Empty,
                QuantityAvailable:  i.QuantityAvailable,
                ReorderThreshold:   i.ReorderThreshold,
                AlertLevel:         alertLevel
            );
        });
    }
}
