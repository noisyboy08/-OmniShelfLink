using Microsoft.AspNetCore.Mvc;

namespace OmniShelfLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly GetLowStockAlertsHandler _handler;

    public InventoryController(GetLowStockAlertsHandler handler)
        => _handler = handler;

    /// <summary>Returns all products below reorder threshold with alert severity level.</summary>
    [HttpGet("alerts")]
    [ProducesResponseType(typeof(IEnumerable<StockAlertDto>), 200)]
    public async Task<IActionResult> GetStockAlerts(CancellationToken ct)
    {
        var alerts = await _handler.HandleAsync(new GetLowStockAlertsQuery(), ct);
        return Ok(alerts);
    }
}
