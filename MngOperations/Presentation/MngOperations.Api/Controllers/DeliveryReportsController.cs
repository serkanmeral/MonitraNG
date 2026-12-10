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

    public DeliveryReportsController(IDeliveryReportService reports)
    {
        _reports = reports;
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
}
