using Microsoft.AspNetCore.Mvc;

namespace OmniShelfLink.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly GetDeliveryClusterHandler _handler;

    public RoutesController(GetDeliveryClusterHandler handler)
        => _handler = handler;

    /// <summary>Returns geospatial delivery cluster summary. Drives the dispatch desk map view.</summary>
    [HttpGet("clusters")]
    [ProducesResponseType(typeof(IEnumerable<ClusterMapDto>), 200)]
    public async Task<IActionResult> GetClusters(CancellationToken ct)
    {
        var clusters = await _handler.HandleAsync(new GetDeliveryClusterQuery(), ct);
        return Ok(clusters);
    }
}
