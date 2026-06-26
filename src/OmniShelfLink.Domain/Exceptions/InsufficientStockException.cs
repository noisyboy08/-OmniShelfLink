namespace OmniShelfLink.Domain.Exceptions;

public class InsufficientStockException : Exception
{
    public int ProductId    { get; }
    public int Available    { get; }
    public int Requested    { get; }

    public InsufficientStockException(int productId, int available, int requested)
        : base($"Insufficient stock for ProductId {productId}. Available: {available}, Requested: {requested}.")
    {
        ProductId = productId;
        Available = available;
        Requested = requested;
    }
}
