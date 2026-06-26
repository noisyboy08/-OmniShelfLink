namespace OmniShelfLink.Application.Handlers;

public class GetDeliveryClusterHandler
{
    private readonly IRouteRepository _routes;

    public GetDeliveryClusterHandler(IRouteRepository routes)
        => _routes = routes;

    public async Task<IEnumerable<ClusterMapDto>> HandleAsync(
        GetDeliveryClusterQuery query, CancellationToken ct = default)
    {
        var summaries = await _routes.GetClusterSummaryAsync(ct);

        return summaries.Select(s => new ClusterMapDto(
            Zone:            s.Zone.ToString(),
            StoreCount:      s.StoreCount,
            PendingOrders:   s.PendingOrders,
            TotalWeightKg:   s.TotalWeightKg,
            TotalValueINR:   s.TotalValueINR,
            ReadyToDispatch: s.TotalWeightKg >= 150 || s.TotalValueINR >= 15000
        ));
    }
}
