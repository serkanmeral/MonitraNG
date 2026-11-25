using Asp.Versioning;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngReactor.Application.Abstractions.Ingest;

namespace MngReactor.Api.Controllers.Monitoring;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/metrics")]
[ApiController]
[Authorize]
public class MetricsController : ControllerBase
{
    private readonly IMonMetricsRepository _metrics;

    public MetricsController(IMonMetricsRepository metrics)
    {
        _metrics = metrics;
    }

    /// <summary>
    /// Last 24h sample for each host.* and component.* series.
    /// </summary>
    [HttpGet("latest")]
    public async Task<IActionResult> Latest([FromQuery] string? assetId, CancellationToken cancellationToken)
    {
        var domain = await ReadDomainAsync();
        if (string.IsNullOrEmpty(domain))
            return Unauthorized();

        var items = await _metrics.GetLatestAsync(domain, assetId, cancellationToken);
        return Ok(new { items });
    }

    private async Task<string?> ReadDomainAsync()
    {
        var authHeader = Request.Headers.Authorization.FirstOrDefault();
        var tokenValue = authHeader != null && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authHeader["Bearer ".Length..]
            : null;
        if (string.IsNullOrEmpty(tokenValue))
        {
            var auth = await HttpContext.AuthenticateAsync();
            tokenValue = auth.Properties?.Items?.FirstOrDefault(x => x.Key == ".Token.access_token").Value;
        }
        if (string.IsNullOrEmpty(tokenValue))
            return null;

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(tokenValue);
        return token.Claims.FirstOrDefault(c => c.Type == "domain_name" || c.Type == "domain")?.Value;
    }
}
