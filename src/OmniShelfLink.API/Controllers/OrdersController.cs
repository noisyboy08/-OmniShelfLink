using Microsoft.AspNetCore.Mvc;

namespace OmniShelfLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly ClaimStockHandler    _claimHandler;
    private readonly DispatchBatchHandler _dispatchHandler;

    public OrdersController(
        ClaimStockHandler    claimHandler,
        DispatchBatchHandler dispatchHandler)
    {
        _claimHandler    = claimHandler;
        _dispatchHandler = dispatchHandler;
    }

    /// <summary>Claims warehouse stock for a Kirana store order.</summary>
    [HttpPost("claim")]
    [ProducesResponseType(typeof(StockClaimResult), 200)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> ClaimStock(
        [FromBody] ClaimStockCommand command, CancellationToken ct)
    {
        var result = await _claimHandler.HandleAsync(command, ct);
        return Ok(result);
    }

    /// <summary>Dispatches a validated order batch. Executes Unit of Work atomically.</summary>
    [HttpPost("dispatch")]
    [ProducesResponseType(typeof(DispatchResultDto), 200)]
    [ProducesResponseType(422)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> DispatchBatch(
        [FromBody] DispatchRequestDto request, CancellationToken ct)
    {
        var result = await _dispatchHandler.HandleAsync(
            new DispatchBatchCommand(request), ct);
        return Ok(result);
    }

    /// <summary>Retrieves all pending order batches, optionally filtered by cluster zone.</summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(IEnumerable<OrderBatchDto>), 200)]
    public async Task<IActionResult> GetPendingOrders(
        [FromQuery] string? zone,
        [FromServices] GetPendingOrdersHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetPendingOrdersQuery(zone), ct);
        return Ok(result);
    }
}
