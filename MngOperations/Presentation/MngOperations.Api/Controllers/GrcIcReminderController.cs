using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/ic-reminders")]
[Authorize]
public sealed class GrcIcReminderController : ControllerBase
{
    private readonly IGrcIcReminderService _reminders;
    private readonly ILogger<GrcIcReminderController> _logger;

    public GrcIcReminderController(
        IGrcIcReminderService reminders,
        ILogger<GrcIcReminderController> logger)
    {
        _reminders = reminders;
        _logger = logger;
    }

    /// <summary>
    /// Open internal-control actions notify the assignee on the configured days.
    /// Called by the domain scheduler job grc-ic-hatirlatma.
    /// </summary>
    [HttpPost("scan")]
    [ProducesResponseType(typeof(GrcIcReminderScanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Scan(CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC IC reminder scan requested");
        var result = await _reminders.ScanAsync(cancellationToken);
        return Ok(result);
    }
}
