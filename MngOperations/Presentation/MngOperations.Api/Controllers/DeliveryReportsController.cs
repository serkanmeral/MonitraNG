using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Reports;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/reports")]
[Authorize]
public sealed class DeliveryReportsController : ControllerBase
{
    private readonly IDeliveryReportService _reports;
    private readonly IWeeklyBriefingDispatchService _briefing;

    public DeliveryReportsController(
        IDeliveryReportService reports,
        IWeeklyBriefingDispatchService briefing)
    {
        _reports = reports;
        _briefing = briefing;
    }

    /// <summary>
    /// Seçilen çalışma alanlarında aralıkta kapanan işler. Sayı, kapatan kişiye yazılır.
    /// </summary>
    [HttpGet("delivery")]
    [ProducesResponseType(typeof(DeliveryReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        [FromQuery] string? workspaceIds,
        CancellationToken cancellationToken)
    {
        var ids = (workspaceIds ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var report = await _reports.GetAsync(from, to, ids, cancellationToken);
        return Ok(report);
    }

    /// <summary>
    /// Teknoloji Ofisi haftalık sunumunu üretir, belge klasörüne koyar ve gruba bağlantı postalar.
    /// </summary>
    [HttpPost("weekly-briefing/dispatch")]
    [ProducesResponseType(typeof(WeeklyBriefingDispatchResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Dispatch(
        [FromQuery] bool sendMail = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _briefing.DispatchAsync(sendMail, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Yönetim sunumunu üretir. Gövde, hazır ofis sunumlarının bölümleridir.
    /// sendMail true ise Yönetim grubuna gider. onlyTo doluysa posta yalnız o adrese gider.
    /// </summary>
    [HttpPost("weekly-briefing/management")]
    [ProducesResponseType(typeof(WeeklyBriefingDispatchResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DispatchManagement(
        [FromQuery] bool sendMail = false,
        [FromQuery] string? onlyTo = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _briefing.DispatchManagementAsync(sendMail, onlyTo, cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Tasarım Ofisi sunumunu üretir. sendMail true ise Tasarim grubuna gider.
    /// onlyTo doluysa posta yalnız o adrese gider.
    /// </summary>
    [HttpPost("weekly-briefing/design")]
    [ProducesResponseType(typeof(WeeklyBriefingDispatchResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DispatchDesign(
        [FromQuery] bool sendMail = false,
        [FromQuery] string? onlyTo = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _briefing.DispatchDesignAsync(sendMail, onlyTo, cancellationToken);
        return Ok(result);
    }
}
