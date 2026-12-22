using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/risk-acceptance")]
[Authorize]
public sealed class GrcRiskAcceptanceController : ControllerBase
{
    private readonly IGrcRiskAcceptanceService _acceptance;
    private readonly ILogger<GrcRiskAcceptanceController> _logger;

    public GrcRiskAcceptanceController(
        IGrcRiskAcceptanceService acceptance,
        ILogger<GrcRiskAcceptanceController> logger)
    {
        _acceptance = acceptance;
        _logger = logger;
    }

    [HttpPost("notify")]
    [ProducesResponseType(typeof(GrcRiskAcceptanceNotifyResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Notify([FromBody] GrcRiskAcceptanceNotifyRequest request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC risk acceptance notify requested");
        var result = await _acceptance.NotifyAsync(request.RiskId ?? "", cancellationToken);
        return Ok(result);
    }
}
