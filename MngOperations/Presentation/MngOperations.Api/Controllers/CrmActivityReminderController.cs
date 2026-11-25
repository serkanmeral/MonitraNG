using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Crm;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/activity-reminders")]
[Authorize]
public sealed class CrmActivityReminderController : ControllerBase
{
    private readonly ICrmActivityReminderService _reminders;
    private readonly ILogger<CrmActivityReminderController> _logger;

    public CrmActivityReminderController(
        ICrmActivityReminderService reminders,
        ILogger<CrmActivityReminderController> logger)
    {
        _reminders = reminders;
        _logger = logger;
    }

    /// <summary>
    /// Activities whose next date has arrived notify the opportunity owner, or the account owner.
    /// Called by the domain scheduler job crm-activity-reminder.
    /// </summary>
    [HttpPost("scan")]
    [ProducesResponseType(typeof(CrmActivityReminderScanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Scan(CancellationToken cancellationToken)
    {
        _logger.LogDebug("CRM activity reminder scan requested");
        var result = await _reminders.ScanAsync(cancellationToken);
        return Ok(result);
    }
}
