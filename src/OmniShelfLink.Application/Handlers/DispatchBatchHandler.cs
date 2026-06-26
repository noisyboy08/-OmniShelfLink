namespace OmniShelfLink.Application.Handlers;

public class DispatchBatchHandler
{
    private readonly IUnitOfWork _unitOfWork;

    public DispatchBatchHandler(IUnitOfWork unitOfWork)
        => _unitOfWork = unitOfWork;

    public async Task<DispatchResultDto> HandleAsync(
        DispatchBatchCommand command, CancellationToken ct = default)
    {
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // Step 1: Load batch with all details
            var batch = await _unitOfWork.OrderBatches.GetWithDetailsAsync(
                command.Request.BatchId, ct)
                ?? throw new KeyNotFoundException(
                    $"Batch {command.Request.BatchId} not found.");

            if (batch.Status != OrderStatus.Pending)
                throw new InvalidOperationException(
                    $"Batch {batch.BatchId} is already in '{batch.Status}' state. Cannot dispatch.");

            // Step 2: Validate dispatch threshold rule
            if (!batch.MeetsDispatchThreshold(
                command.Request.MinimumWeightKg,
                command.Request.MinimumValueINR))
            {
                throw new DispatchRuleViolationException(
                    batch.BatchId, batch.TotalWeightKg, batch.TotalValueINR);
            }

            // Step 3: Deduct warehouse stock for all line items atomically
            await _unitOfWork.Inventory.DeductStockAsync(batch.LineItems, ct);

            // Step 4: Create transit manifest
            var manifest = await _unitOfWork.Manifests.CreateFromBatchAsync(batch, ct);
            manifest.VehicleNumber = command.Request.VehicleNumber;
            manifest.DriverName    = command.Request.DriverName;

            // Step 5: Assign cluster delivery routes
            await _unitOfWork.Routes.AssignClusterRoutesAsync(
                manifest.ManifestId, batch.ClusterZone, ct);

            // Step 6: Update batch status
            batch.Status       = OrderStatus.Dispatched;
            batch.DispatchedAt = DateTime.UtcNow;
            _unitOfWork.OrderBatches.Update(batch);

            // Commit all 4 operations atomically — any failure rolls everything back
            await _unitOfWork.CommitAsync(ct);

            return new DispatchResultDto(
                Success:        true,
                BatchId:        batch.BatchId,
                ManifestId:     manifest.ManifestId,
                ClusterZone:    batch.ClusterZone.ToString(),
                TotalRouteStops: manifest.TotalStops,
                Message:        $"Batch {batch.BatchId} dispatched successfully. " +
                                $"Manifest #{manifest.ManifestId} created."
            );
        }
        catch
        {
            await _unitOfWork.RollbackAsync(ct);
            throw;
        }
    }
}
