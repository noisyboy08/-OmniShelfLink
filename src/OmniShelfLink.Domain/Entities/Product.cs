namespace OmniShelfLink.Domain.Entities;

public class Product
{
    public int      ProductId       { get; set; }
    public string   ProductName     { get; set; } = string.Empty;
    public string   SKU             { get; set; } = string.Empty;
    public decimal  UnitWeightKg    { get; set; }
    public decimal  UnitPriceINR    { get; set; }
    public string   Category        { get; set; } = string.Empty;
    public bool     IsActive        { get; set; } = true;
    public DateTime CreatedAt       { get; set; }

    public WarehouseInventory?          Inventory   { get; set; }
    public ICollection<OrderLineItem>   LineItems   { get; set; } = new List<OrderLineItem>();
}
