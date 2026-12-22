using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;

namespace MngOperations.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/grc/ic-ai")]
[Authorize]
public sealed class GrcIcAiController : ControllerBase
{
    private readonly IGrcIcAiService _ai;
    private readonly ILogger<GrcIcAiController> _logger;

    public GrcIcAiController(IGrcIcAiService ai, ILogger<GrcIcAiController> logger)
    {
        _ai = ai;
        _logger = logger;
    }

    [HttpPost("suggest")]
    [ProducesResponseType(typeof(GrcIcAiSuggestionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Suggest([FromBody] GrcIcAiSuggestRequest request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC IC AI suggest requested");
        return Ok(await _ai.SuggestAsync(request, cancellationToken));
    }

    [HttpPost("suggest/stream")]
    public async Task SuggestStream([FromBody] GrcIcAiSuggestRequest request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("GRC IC AI suggest stream requested");
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();
        await Response.StartAsync(cancellationToken);

        async Task WriteEventAsync(string eventName, object payload, CancellationToken writeToken)
        {
            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            await Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", writeToken);
            await Response.Body.FlushAsync(writeToken);
        }

        try
        {
            var result = await _ai.SuggestAsync(
                request,
                cancellationToken,
                (message, ct) => WriteEventAsync("log", new { at = DateTime.Now.ToString("HH:mm:ss"), message }, ct));
            await WriteEventAsync("done", result, cancellationToken);
        }
        catch (OperationCoreException ex)
        {
            try
            {
                await WriteEventAsync("error", new { code = ex.Code, message = ex.Message, messageTr = ex.MessageTr }, CancellationToken.None);
            }
            catch (Exception writeEx)
            {
                _logger.LogDebug(writeEx, "GRC IC AI suggest stream error event could not be written");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GRC IC AI suggest stream failed");
            try
            {
                await WriteEventAsync("error", new { code = "LLM_FAILED", message = ex.Message, messageTr = "Öneri üretilemedi." }, CancellationToken.None);
            }
            catch (Exception writeEx)
            {
                _logger.LogDebug(writeEx, "GRC IC AI suggest stream error event could not be written");
            }
        }
    }

    [HttpPost("accept")]
    [ProducesResponseType(typeof(GrcIcAiSuggestionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Accept([FromBody] GrcIcAiDecisionRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _ai.AcceptAsync(request, cancellationToken));
    }

    [HttpPost("reject")]
    [ProducesResponseType(typeof(GrcIcAiSuggestionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject([FromBody] GrcIcAiDecisionRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _ai.RejectAsync(request.OneriId ?? "", cancellationToken));
    }
}
