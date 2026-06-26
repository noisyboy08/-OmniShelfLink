namespace OmniShelfLink.Application.DTOs;

public record ClusterMapDto(
    string  Zone,
    int     StoreCount,
    int     PendingOrders,
    decimal TotalWeightKg,
    decimal TotalValueINR,
    bool    ReadyToDispatch
);
