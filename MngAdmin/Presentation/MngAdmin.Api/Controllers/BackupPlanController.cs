using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using MngAdmin.Application.Backup.DTOs;
using MngAdmin.Application.Backup.Services;

namespace MngAdmin.Api.Controllers;

/// <summary>
/// Backup plan: local schedule fields and offsite targets.
/// The secret key is stored and never returned.
/// </summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/backup/plan")]
public class BackupPlanController : ControllerBase
{
    private readonly IBackupPlanService _planService;
    private readonly ILogger<BackupPlanController> _logger;

    public BackupPlanController(IBackupPlanService planService, ILogger<BackupPlanController> logger)
    {
        _planService = planService ?? throw new ArgumentNullException(nameof(planService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    [ProducesResponseType(typeof(BackupPlanDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var plan = await _planService.GetAsync(cancellationToken);
        return Ok(plan);
    }

    [HttpPut]
    [ProducesResponseType(typeof(BackupPlanDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Save([FromBody] BackupPlanWriteDto request, CancellationToken cancellationToken)
    {
        try
        {
            var plan = await _planService.SaveAsync(request, cancellationToken);
            return Ok(plan);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Backup plan rejected");
            return BadRequest(new { error = ex.Message });
        }
    }
}
