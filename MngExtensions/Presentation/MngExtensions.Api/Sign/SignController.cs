using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MngExtensions.Application.Configuration;

namespace MngExtensions.Api.Sign;

[ApiController]
[AllowAnonymous]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/sign")]
public sealed class SignController : ControllerBase
{
    private static readonly Regex IdPattern = new("^[A-Za-z0-9_.:-]{8,80}$", RegexOptions.Compiled);
    private readonly SignSessionStore _store;
    private readonly SignLocker _locker;
    private readonly IOptions<MngExtensionsSettings> _settings;

    public SignController(SignSessionStore store, SignLocker locker, IOptions<MngExtensionsSettings> settings)
    {
        _store = store;
        _locker = locker;
        _settings = settings;
    }

    [HttpPost("sessions")]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Create([FromBody] CreateSignBody? body, CancellationToken cancellationToken)
    {
        var token = ReadBearer();
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(StatusCodes.Status401Unauthorized, new { message = "Oturum bulunamadı." });

        var slipId = body?.SlipId?.Trim() ?? "";
        var resourceId = body?.ResourceId?.Trim() ?? "";
        var officerName = Clean(body?.OfficerName, 80);
        var personName = Clean(body?.PersonName, 80);
        var role = body?.Role?.Trim() ?? "";
        var signerId = PersonId(token);
        if (!IdPattern.IsMatch(slipId) || !IdPattern.IsMatch(resourceId) || officerName.Length == 0)
            return BadRequest(new { message = "İmza için tutanak gerekir." });
        if (role.Length > 0 && (role is not ("teslim_eden" or "teslim_alan") || signerId.Length == 0))
            return BadRequest(new { message = "İmza tarafı belli değil." });

        SignPrepared prepared;
        try
        {
            if (role.Length > 0)
                await _locker.EnsureRole(token, slipId, role, signerId, cancellationToken);
            prepared = await _locker.Prepare(token, slipId, resourceId, cancellationToken, role.Length > 0);
        }
        catch (SignFailure error)
        {
            return BadRequest(new { message = error.Message });
        }

        var session = _store.Create(
            token,
            slipId,
            resourceId,
            prepared.FolderId,
            prepared.SlipNo,
            prepared.PersonId,
            personName.Length > 0 ? personName : prepared.PersonId,
            officerName,
            prepared.Lines,
            role,
            signerId);
        var root = (_settings.Value.Pdks.PublicAppBaseUrl ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(root)) root = "https://mng.ankarabt.com";
        return Ok(new
        {
            code = session.Code,
            cancelKey = session.CancelKey,
            pin = session.Pin,
            url = $"{root}/envanter/imza?n={Uri.EscapeDataString(session.Code)}",
            expiresAt = session.ExpiresAt
        });
    }

    [HttpPost("roles")]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> SignRole([FromBody] RoleSignBody? body, CancellationToken cancellationToken)
    {
        var token = ReadBearer();
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(StatusCodes.Status401Unauthorized, new { message = "Oturum bulunamadı." });
        var slipId = body?.SlipId?.Trim() ?? "";
        var role = body?.Role?.Trim() ?? "";
        var signature = DecodePng(body?.Signature);
        var personId = PersonId(token);
        if (!IdPattern.IsMatch(slipId) || signature is null || personId.Length == 0 || role is not ("teslim_eden" or "teslim_alan"))
            return BadRequest(new { message = "İmza çizilmedi." });
        try
        {
            var result = await _locker.ApplyRole(token, slipId, role, personId, Clean(body?.SignerName, 80), signature, ClientIp(), cancellationToken);
            return Ok(new { ok = true, pdfResourceId = result.PdfResourceId });
        }
        catch (SignFailure error)
        {
            return BadRequest(new { message = error.Message });
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { message = "İmza kaydedilemedi." });
        }
    }

    [HttpGet("verify")]
    public async Task<IActionResult> Verify([FromQuery] string? slipId, CancellationToken cancellationToken)
    {
        var token = ReadBearer();
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(StatusCodes.Status401Unauthorized, new { message = "Oturum bulunamadı." });
        var id = slipId?.Trim() ?? "";
        if (!IdPattern.IsMatch(id))
            return BadRequest(new { message = "Fiş belli değil." });
        try
        {
            var check = await _locker.Check(token, id, cancellationToken);
            return Ok(new { status = check.Status, message = check.Message, code = check.Code });
        }
        catch (SignFailure error)
        {
            return BadRequest(new { message = error.Message });
        }
    }

    [HttpGet("sessions/{code}")]
    public IActionResult Read(string code)
    {
        var session = _store.Find(code);
        if (session is null) return NotFound(new { message = "Bu kodun süresi doldu." });
        if (KeysMatch(Request.Headers["X-Sign-Key"].ToString(), session.CancelKey))
        {
            return Ok(new
            {
                status = SignSessionStore.LiveStatus(session),
                expiresAt = session.ExpiresAt,
                pdfResourceId = session.PdfResourceId
            });
        }

        if (SignSessionStore.LiveStatus(session) == "waiting") session.Status = "opened";
        return Ok(new
        {
            status = SignSessionStore.LiveStatus(session),
            expiresAt = session.ExpiresAt,
            slipNo = session.SlipNo,
            personName = session.PersonName,
            role = session.Role,
            lines = session.Lines
        });
    }

    [HttpDelete("sessions/{code}")]
    public IActionResult Cancel(string code)
    {
        var session = _store.Find(code);
        if (session is null) return Ok(new { ok = true });
        if (!KeysMatch(Request.Headers["X-Sign-Key"].ToString(), session.CancelKey))
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Kod kapatılamadı." });
        if (SignSessionStore.LiveStatus(session) is not ("done" or "signing")) _store.Close(session, "cancelled");
        return Ok(new { ok = true });
    }

    [HttpPost("sessions/{code}")]
    [RequestSizeLimit(2_000_000)]
    public async Task<IActionResult> Submit(string code, [FromBody] SubmitSignBody? body, CancellationToken cancellationToken)
    {
        var session = _store.Find(code);
        if (session is null) return NotFound(new { message = "Bu kodun süresi doldu." });
        var status = SignSessionStore.LiveStatus(session);
        if (status is "expired" or "cancelled")
            return StatusCode(StatusCodes.Status410Gone, new { message = "Bu kod artık imza kabul etmiyor." });
        if (status == "done") return Ok(new { ok = true });
        if (status == "signing") return StatusCode(StatusCodes.Status409Conflict, new { message = "İmza kaydediliyor." });

        var pin = (body?.Pin ?? "").Trim();
        var signature = DecodePng(body?.Signature);
        if (signature is null) return BadRequest(new { message = "İmza çizilmedi." });
        if (!PinMatches(pin, session.Pin))
        {
            session.PinAttempts += 1;
            if (session.PinAttempts >= 5) _store.Close(session, "cancelled");
            return BadRequest(new { message = session.PinAttempts >= 5 ? "Kod kapatıldı. Bilgisayardan yeni kod açın." : "Kod hatalı." });
        }

        lock (session.Gate)
        {
            if (session.Status is "signing" or "done") return StatusCode(StatusCodes.Status409Conflict, new { message = "İmza kaydediliyor." });
            session.Status = "signing";
        }

        try
        {
            var result = session.Role is "teslim_eden" or "teslim_alan"
                ? await _locker.ApplyRole(session.AccessToken, session.SlipId, session.Role, session.SignerId, session.OfficerName, signature, ClientIp(), cancellationToken)
                : await _locker.Lock(session, signature, ClientIp(), cancellationToken);
            session.PdfResourceId = result.PdfResourceId;
            session.DocumentHash = result.DocumentHash;
            _store.Close(session, "done");
            return Ok(new { ok = true });
        }
        catch (SignFailure error)
        {
            if (session.Status == "signing") session.Status = "opened";
            return StatusCode(StatusCodes.Status502BadGateway, new { message = error.Message });
        }
        catch (Exception)
        {
            if (session.Status == "signing") session.Status = "opened";
            return StatusCode(StatusCodes.Status502BadGateway, new { message = "İmza kaydedilemedi." });
        }
    }

    private static string PersonId(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2) return "";
        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var document = System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(payload));
            if (!document.RootElement.TryGetProperty("mng_person_id", out var claim)) return "";
            var raw = claim.ValueKind == System.Text.Json.JsonValueKind.String ? claim.GetString() ?? "" : "";
            var trimmed = raw.Trim();
            if (trimmed.Length == 0 || trimmed[0] != '{') return trimmed;
            using var person = System.Text.Json.JsonDocument.Parse(trimmed);
            foreach (var name in new[] { "__dataId", "id", "userId" })
            {
                if (person.RootElement.TryGetProperty(name, out var id) && id.ValueKind == System.Text.Json.JsonValueKind.String)
                {
                    var text = id.GetString()?.Trim() ?? "";
                    if (text.Length > 0) return text;
                }
            }
        }
        catch (Exception)
        {
            return "";
        }
        return "";
    }

    private string ReadBearer()
    {
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = header["Bearer ".Length..].Trim();
            if (token.Length > 0) return token;
        }
        return Request.Cookies["access_token"]?.Trim() ?? "";
    }

    private string ClientIp()
    {
        var forwarded = Request.Headers["X-Forwarded-For"].ToString().Split(',')[0].Trim();
        if (forwarded.Length > 0 && forwarded.Length <= 64) return forwarded;
        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
    }

    private static string Clean(string? value, int max)
    {
        var text = Regex.Replace(value ?? "", "\\s+", " ").Trim();
        return text.Length <= max ? text : text[..max];
    }

    private static byte[]? DecodePng(string? raw)
    {
        var text = (raw ?? "").Trim();
        var comma = text.IndexOf(',');
        if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0) text = text[(comma + 1)..];
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return null;
        }
        if (bytes.Length is < 400 or > 500_000) return null;
        if (bytes.Length < 24 || bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4e || bytes[3] != 0x47) return null;
        return bytes;
    }

    private static bool KeysMatch(string left, string right)
    {
        var a = System.Text.Encoding.UTF8.GetBytes(left ?? "");
        var b = System.Text.Encoding.UTF8.GetBytes(right ?? "");
        return a.Length > 0 && a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static bool PinMatches(string left, string right)
    {
        var a = System.Text.Encoding.UTF8.GetBytes((left ?? "").PadRight(4));
        var b = System.Text.Encoding.UTF8.GetBytes((right ?? "").PadRight(4));
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b) && left == right;
    }

    public sealed class CreateSignBody
    {
        public string? SlipId { get; set; }
        public string? ResourceId { get; set; }
        public string? OfficerName { get; set; }
        public string? PersonName { get; set; }
        public string? Role { get; set; }
    }

    public sealed class SubmitSignBody
    {
        public string? Pin { get; set; }
        public string? Signature { get; set; }
    }

    public sealed class RoleSignBody
    {
        public string? SlipId { get; set; }
        public string? Role { get; set; }
        public string? SignerName { get; set; }
        public string? Signature { get; set; }
    }
}
