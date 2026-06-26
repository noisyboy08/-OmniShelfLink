namespace OmniShelfLink.Domain.Entities;

public class OrderLineItem
{
    public int      LineItemId      { get; set; }
    public int      BatchId         { get; set; }
    public int      ProductId       { get; set; }
    public int      RequestedQty    { get; set; }
    public decimal  UnitPriceINR    { get; set; }
    public decimal  LineWeightKg    { get; set; }
    public decimal  LineValueINR    { get; set; }
    public bool     IsClaimed       { get; set; }
    public DateTime? ClaimedAt      { get; set; }

    public OrderBatch?  Batch   { get; set; }
    public Product?     Product { get; set; }
}
