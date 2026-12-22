using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/risk-reminders")]
[Authorize]
public sealed class GrcRiskReminderController : ControllerBase
{
    private readonly IGrcRiskReminderService _reminders;
    private readonly ILogger<GrcRiskReminderController> _logger;

    public GrcRiskReminderController(
        IGrcRiskReminderService reminders,
        ILogger<GrcRiskReminderController> logger)
    {
        _reminders = reminders;
        _logger = logger;
    }

    [HttpPost("scan")]
    [ProducesResponseType(typeof(GrcIcReminderScanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Scan(CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC risk reminder scan requested");
        var result = await _reminders.ScanAsync(cancellationToken);
        return Ok(result);
    }
}
