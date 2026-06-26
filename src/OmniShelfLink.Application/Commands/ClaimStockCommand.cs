namespace OmniShelfLink.Application.Commands;
public record ClaimStockCommand(int StoreId, int ProductId, int Quantity);
