using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/id-reports")]
[Authorize]
public sealed class GrcIdReportController : ControllerBase
{
    private readonly IGrcIdMonthlyReportService _reports;
    private readonly ILogger<GrcIdReportController> _logger;

    public GrcIdReportController(
        IGrcIdMonthlyReportService reports,
        ILogger<GrcIdReportController> logger)
    {
        _reports = reports;
        _logger = logger;
    }

    [HttpPost("monthly")]
    [ProducesResponseType(typeof(GrcIdMonthlyReportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Monthly(CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC ID monthly report requested");
        var result = await _reports.SendAsync(cancellationToken);
        return Ok(result);
    }
}
