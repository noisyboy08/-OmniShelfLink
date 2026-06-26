namespace OmniShelfLink.Domain.Exceptions;

public class DispatchRuleViolationException : Exception
{
    public int     BatchId       { get; }
    public decimal ActualWeight  { get; }
    public decimal ActualValue   { get; }

    public DispatchRuleViolationException(int batchId, decimal actualWeight, decimal actualValue)
        : base($"Batch {batchId} does not meet dispatch thresholds. " +
               $"Weight: {actualWeight}kg, Value: ₹{actualValue}. " +
               $"Required: ≥150kg OR ≥₹15,000.")
    {
        BatchId      = batchId;
        ActualWeight = actualWeight;
        ActualValue  = actualValue;
    }
}
