namespace OmniShelfLink.Application.DTOs;

public record OrderBatchDto(
    int         BatchId,
    int         StoreId,
    string      StoreName,
    string      Status,
    decimal     TotalWeightKg,
    decimal     TotalValueINR,
    string      ClusterZone,
    DateTime    CreatedAt,
    List<LineItemDto> LineItems
);

public record LineItemDto(
    int     ProductId,
    string  ProductName,
    int     RequestedQty,
    decimal UnitPriceINR,
    decimal LineValueINR
);
