namespace OmniShelfLink.Application.Handlers;

public class ClaimStockHandler
{
    private readonly IInventoryRepository _inventory;

    public ClaimStockHandler(IInventoryRepository inventory)
        => _inventory = inventory;

    public async Task<StockClaimResult> HandleAsync(
        ClaimStockCommand command, CancellationToken ct = default)
    {
        var result = await _inventory.ClaimStockAsync(
            command.StoreId, command.ProductId, command.Quantity, ct);

        if (!result.Success)
        {
            throw result.ResultCode switch
            {
                1 => new InsufficientStockException(command.ProductId, 0, command.Quantity),
                2 => new KeyNotFoundException($"Product {command.ProductId} not found."),
                _ => new ConcurrentClaimException(result.Message)
            };
        }

        return result;
    }
}
