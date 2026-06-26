namespace OmniShelfLink.Application.Handlers;

public class GetPendingOrdersHandler
{
    private readonly IOrderBatchRepository _orderBatches;

    public GetPendingOrdersHandler(IOrderBatchRepository orderBatches)
        => _orderBatches = orderBatches;

    public async Task<IEnumerable<OrderBatchDto>> HandleAsync(
        GetPendingOrdersQuery query, CancellationToken ct = default)
    {
        IEnumerable<OrderBatch> batches;

        if (!string.IsNullOrWhiteSpace(query.ClusterZoneFilter)
            && Enum.TryParse<ClusterZone>(query.ClusterZoneFilter, true, out var zone))
        {
            batches = await _orderBatches.GetBatchesByClusterAsync(zone, ct);
        }
        else
        {
            batches = await _orderBatches.GetPendingBatchesAsync(ct);
        }

        return batches.Select(b => new OrderBatchDto(
            BatchId:       b.BatchId,
            StoreId:       b.StoreId,
            StoreName:     b.Store?.StoreName ?? "Unknown Store",
            Status:        b.Status.ToString(),
            TotalWeightKg: b.TotalWeightKg,
            TotalValueINR: b.TotalValueINR,
            ClusterZone:   b.ClusterZone.ToString(),
            CreatedAt:     b.CreatedAt,
            LineItems:     b.LineItems.Select(l => new LineItemDto(
                ProductId:   l.ProductId,
                ProductName: l.Product?.ProductName ?? "Unknown",
                RequestedQty: l.RequestedQty,
                UnitPriceINR: l.UnitPriceINR,
                LineValueINR: l.LineValueINR
            )).ToList()
        ));
    }
}
