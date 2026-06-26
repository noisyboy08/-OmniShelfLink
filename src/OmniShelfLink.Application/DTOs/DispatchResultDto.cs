namespace OmniShelfLink.Application.DTOs;

public record DispatchResultDto(
    bool    Success,
    int     BatchId,
    int     ManifestId,
    string  ClusterZone,
    int     TotalRouteStops,
    string  Message
);
