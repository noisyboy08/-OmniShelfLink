namespace OmniShelfLink.Domain.Entities;

public class WarehouseInventory
{
    public int      InventoryId         { get; set; }
    public int      ProductId           { get; set; }
    public int      QuantityAvailable   { get; set; }
    public int      ReorderThreshold    { get; set; }
    public DateTime LastRestockedAt     { get; set; }
    public DateTime UpdatedAt           { get; set; }

    public Product? Product { get; set; }

    public bool IsBelowThreshold => QuantityAvailable <= ReorderThreshold;
}
