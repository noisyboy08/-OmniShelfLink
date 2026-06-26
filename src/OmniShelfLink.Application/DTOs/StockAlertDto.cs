namespace OmniShelfLink.Application.DTOs;

public record StockAlertDto(
    int     ProductId,
    string  ProductName,
    string  SKU,
    int     QuantityAvailable,
    int     ReorderThreshold,
    string  AlertLevel   // CRITICAL (<20%), WARNING (<50%), OK
);
