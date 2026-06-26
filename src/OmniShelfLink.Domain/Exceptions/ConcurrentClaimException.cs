namespace OmniShelfLink.Domain.Exceptions;

public class ConcurrentClaimException : Exception
{
    public ConcurrentClaimException(string message) : base(message) { }
}
