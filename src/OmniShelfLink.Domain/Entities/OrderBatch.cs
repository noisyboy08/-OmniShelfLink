namespace OmniShelfLink.Domain.Entities;

public class OrderBatch
{
    public int          BatchId         { get; set; }
    public int          StoreId         { get; set; }
    public OrderStatus  Status          { get; set; } = OrderStatus.Pending;
    public decimal      TotalWeightKg   { get; set; }
    public decimal      TotalValueINR   { get; set; }
    public ClusterZone  ClusterZone     { get; set; }
    public DateTime     CreatedAt       { get; set; }
    public DateTime?    DispatchedAt    { get; set; }
    public DateTime?    DeliveredAt     { get; set; }

    public Store?                       Store       { get; set; }
    public ICollection<OrderLineItem>   LineItems   { get; set; } = new List<OrderLineItem>();
    public TransitManifest?             Manifest    { get; set; }

    public bool MeetsDispatchThreshold(decimal minWeightKg, decimal minValueINR)
        => TotalWeightKg >= minWeightKg || TotalValueINR >= minValueINR;
}
