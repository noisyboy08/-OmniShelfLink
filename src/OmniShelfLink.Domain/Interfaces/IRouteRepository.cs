namespace OmniShelfLink.Domain.Interfaces;

public interface IRouteRepository : IRepository<DeliveryRoute>
{
    Task AssignClusterRoutesAsync(int manifestId, ClusterZone zone, CancellationToken ct = default);
    Task<IEnumerable<ClusterSummary>> GetClusterSummaryAsync(CancellationToken ct = default);
}

public record ClusterSummary(
    ClusterZone Zone,
    int         StoreCount,
    int         PendingOrders,
    decimal     TotalWeightKg,
    decimal     TotalValueINR
);
