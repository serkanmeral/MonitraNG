using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/id-reminders")]
[Authorize]
public sealed class GrcIdReminderController : ControllerBase
{
    private readonly IGrcIdReminderService _reminders;
    private readonly ILogger<GrcIdReminderController> _logger;

    public GrcIdReminderController(
        IGrcIdReminderService reminders,
        ILogger<GrcIdReminderController> logger)
    {
        _reminders = reminders;
        _logger = logger;
    }

    [HttpPost("scan")]
    [ProducesResponseType(typeof(GrcIcReminderScanResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Scan(CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC ID reminder scan requested");
        var result = await _reminders.ScanAsync(cancellationToken);
        return Ok(result);
    }
}
