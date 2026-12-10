using Asp.Versioning;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MngExtensions.Application.Configuration;

namespace MngExtensions.Api.Capture;

[ApiController]
[AllowAnonymous]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/capture")]
public sealed class CaptureController : ControllerBase
{
    private const int MaxBytes = 10 * 1024 * 1024;
    private static readonly Regex DatasetPattern = new("^[A-Za-z][A-Za-z0-9_]{0,63}$", RegexOptions.Compiled);
    private static readonly Regex IdPattern = new("^[A-Za-z0-9_.:-]{8,80}$", RegexOptions.Compiled);
    private static readonly Regex RelationPattern = new("^[a-z]{1,32}$", RegexOptions.Compiled);

    private readonly CaptureSessionStore _store;
    private readonly IHttpClientFactory _http;
    private readonly IOptions<MngExtensionsSettings> _settings;

    public CaptureController(CaptureSessionStore store, IHttpClientFactory http, IOptions<MngExtensionsSettings> settings)
    {
        _store = store;
        _http = http;
        _settings = settings;
    }

    [HttpPost("sessions")]
    public IActionResult Create([FromBody] CreateCaptureBody? body)
    {
        var token = ReadBearer();
        if (string.IsNullOrWhiteSpace(token))
            return StatusCode(StatusCodes.Status401Unauthorized, new { message = "Oturum bulunamadı." });

        var datasetName = body?.DatasetName?.Trim() ?? "";
        var dataId = body?.DataId?.Trim() ?? "";
        var folderId = body?.FolderId?.Trim() ?? "";
        var relation = body?.RelationType?.Trim() ?? "";
        if (!RelationPattern.IsMatch(relation)) relation = "reference";
        if (!DatasetPattern.IsMatch(datasetName) || !IdPattern.IsMatch(dataId) || !IdPattern.IsMatch(folderId))
            return BadRequest(new { message = "Fotoğraf oturumu için satır ve klasör gerekir." });

        var lines = (body?.Lines ?? new List<CaptureLine>())
            .Select(CleanLine)
            .Where(line => line is not null)
            .Cast<CaptureLine>()
            .Take(6)
            .ToArray();
        var session = _store.Create(token, datasetName, dataId, folderId, relation, lines);
        var root = (_settings.Value.Pdks.PublicAppBaseUrl ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(root)) root = "https://mng.ankarabt.com";
        return Ok(new
        {
            code = session.Code,
            cancelKey = session.CancelKey,
            url = $"{root}/envanter/foto?n={Uri.EscapeDataString(session.Code)}",
            expiresAt = session.ExpiresAt
        });
    }

    [HttpGet("sessions/{code}")]
    public IActionResult Read(string code)
    {
        var session = _store.Find(code);
        if (session is null) return NotFound(new { message = "Bu kodun süresi doldu." });
        if (KeysMatch(Request.Headers["X-Capture-Key"].ToString(), session.CancelKey))
        {
            return Ok(new
            {
                status = CaptureSessionStore.LiveStatus(session),
                expiresAt = session.ExpiresAt,
                uploaded = session.Uploaded,
                remaining = Math.Max(0, session.MaxFiles - session.Uploaded),
                resourceIds = session.ResourceIds.ToArray()
            });
        }

        if (CaptureSessionStore.LiveStatus(session) == "waiting") session.Status = "opened";
        return Ok(new
        {
            status = CaptureSessionStore.LiveStatus(session),
            expiresAt = session.ExpiresAt,
            remaining = Math.Max(0, session.MaxFiles - session.Uploaded),
            lines = session.Lines
        });
    }

    [HttpDelete("sessions/{code}")]
    public IActionResult Cancel(string code)
    {
        var session = _store.Find(code);
        if (session is null) return Ok(new { ok = true });
        if (!KeysMatch(Request.Headers["X-Capture-Key"].ToString(), session.CancelKey))
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Kod kapatılamadı." });
        if (CaptureSessionStore.LiveStatus(session) != "done") _store.Close(session, "cancelled");
        return Ok(new { ok = true });
    }

    [HttpPost("sessions/{code}/finish")]
    public IActionResult Finish(string code)
    {
        var session = _store.Find(code);
        if (session is null) return NotFound(new { message = "Bu kodun süresi doldu." });
        var status = CaptureSessionStore.LiveStatus(session);
        if (status is "expired" or "cancelled")
            return StatusCode(StatusCodes.Status410Gone, new { message = "Bu kod artık fotoğraf kabul etmiyor." });
        if (status == "done") return Ok(new { ok = true, uploaded = session.Uploaded });
        if (session.Uploaded < 1) return BadRequest(new { message = "Gönderilecek fotoğraf yok." });
        _store.Close(session, "done");
        return Ok(new { ok = true, uploaded = session.Uploaded });
    }

    [HttpPost("sessions/{code}/photos")]
    [RequestSizeLimit(12_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 12_000_000)]
    public async Task<IActionResult> Photo(string code, IFormFile? file, CancellationToken cancellationToken)
    {
        var session = _store.Find(code);
        if (session is null) return NotFound(new { message = "Bu kodun süresi doldu." });

        lock (session.Gate)
        {
            var status = CaptureSessionStore.LiveStatus(session);
            if (status is "expired" or "cancelled" or "done")
                return StatusCode(StatusCodes.Status410Gone, new { message = "Bu kod artık fotoğraf kabul etmiyor." });
            if (status == "uploading")
                return StatusCode(StatusCodes.Status409Conflict, new { message = "Bir yükleme sürüyor." });
            if (session.Uploaded >= session.MaxFiles)
                return StatusCode(StatusCodes.Status409Conflict, new { message = "Bu kod için fotoğraf sınırı doldu." });
            if (file is null || file.Length == 0)
                return BadRequest(new { message = "Fotoğraf seçilmedi." });
            if (file.Length > MaxBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new { message = "Fotoğraf 10 MB sınırını aşıyor." });
            session.Status = "uploading";
        }

        try
        {
            await using var stream = file!.OpenReadStream();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            var kind = Sniff(bytes);
            if (kind is null)
            {
                session.Status = "opened";
                return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { message = "Yalnızca fotoğraf gönderilebilir." });
            }

            var settings = _settings.Value;
            var name = PhotoName(kind.Value.Ext);
            var client = _http.CreateClient("CaptureUpload");
            var documentUrl = $"{settings.Document.BaseUrl.TrimEnd('/')}/api/v1/resources/file";
            using var create = new HttpRequestMessage(HttpMethod.Post, documentUrl)
            {
                Content = JsonContent.Create(new
                {
                    parentId = session.FolderId,
                    name,
                    originalFileName = name,
                    content = Convert.ToBase64String(bytes),
                    mimeType = kind.Value.Mime,
                    extension = kind.Value.Ext,
                    size = bytes.Length
                })
            };
            create.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            using var created = await client.SendAsync(create, cancellationToken);
            if (created.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                session.Status = "opened";
                return StatusCode(StatusCodes.Status401Unauthorized, new { message = "Bilgisayar oturumunun süresi doldu. Yeni kod açın." });
            }
            if (!created.IsSuccessStatusCode)
            {
                session.Status = "opened";
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "Fotoğraf bağlanamadı." });
            }

            var resourceId = await ReadResourceId(created, cancellationToken);
            if (string.IsNullOrWhiteSpace(resourceId))
            {
                session.Status = "opened";
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "Fotoğraf bağlanamadı." });
            }

            var data = settings.DataGateway;
            var linkUrl = $"{data.BaseUrl.TrimEnd('/')}/api/{data.ApiVersion}/data/dm_resource_links";
            using var link = new HttpRequestMessage(HttpMethod.Post, linkUrl)
            {
                Content = JsonContent.Create(new
                {
                    resourceId,
                    targetModule = "dataGateway",
                    targetType = "datasetRow",
                    targetId = session.DataId,
                    datasetName = session.DatasetName,
                    relationType = session.RelationType
                })
            };
            link.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            using var linked = await client.SendAsync(link, cancellationToken);
            if (!linked.IsSuccessStatusCode)
            {
                session.Status = "opened";
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "Fotoğraf bağlanamadı." });
            }

            lock (session.Gate)
            {
                session.Uploaded += 1;
                session.ResourceIds.Add(resourceId);
                session.Status = "opened";
            }
            return Ok(new
            {
                resourceId,
                uploaded = session.Uploaded,
                remaining = Math.Max(0, session.MaxFiles - session.Uploaded)
            });
        }
        catch (Exception)
        {
            session.Status = "opened";
            return StatusCode(StatusCodes.Status502BadGateway, new { message = "Fotoğraf bağlanamadı." });
        }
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

    private static CaptureLine? CleanLine(CaptureLine? line)
    {
        var label = Regex.Replace(line?.Label ?? "", "\\s+", " ").Trim();
        var value = Regex.Replace(line?.Value ?? "", "<[^>]*>", "");
        value = Regex.Replace(value, "\\s+", " ").Trim();
        if (label.Length is 0 or > 40 || value.Length is 0 or > 160) return null;
        return new CaptureLine { Label = label, Value = value };
    }

    private static bool KeysMatch(string left, string right)
    {
        var a = System.Text.Encoding.UTF8.GetBytes(left ?? "");
        var b = System.Text.Encoding.UTF8.GetBytes(right ?? "");
        return a.Length > 0 && a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static async Task<string> ReadResourceId(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return FindId(document.RootElement);
    }

    private static string FindId(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object) return "";
        if (element.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String) return id.GetString() ?? "";
        if (element.TryGetProperty("Id", out var pascal) && pascal.ValueKind == JsonValueKind.String) return pascal.GetString() ?? "";
        if (element.TryGetProperty("data", out var data)) return FindId(data);
        if (element.TryGetProperty("Data", out var dataPascal)) return FindId(dataPascal);
        return "";
    }

    private static (string Ext, string Mime)? Sniff(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) return ("jpg", "image/jpeg");
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4e && bytes[3] == 0x47) return ("png", "image/png");
        if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
            && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
            return ("webp", "image/webp");
        if (bytes.Length >= 12 && bytes[4] == 0x66 && bytes[5] == 0x74 && bytes[6] == 0x79 && bytes[7] == 0x70)
        {
            var brand = System.Text.Encoding.ASCII.GetString(bytes, 8, 4).ToLowerInvariant();
            if (brand is "heic" or "heif" or "mif1" or "msf1") return ("heic", "image/heic");
        }
        return null;
    }

    private static string PhotoName(string ext)
    {
        var now = DateTime.Now;
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant();
        return $"foto-{now:yyyyMMdd-HHmmss}-{suffix}.{ext}";
    }

    public sealed class CreateCaptureBody
    {
        public string? DatasetName { get; set; }
        public string? DataId { get; set; }
        public string? FolderId { get; set; }
        public string? RelationType { get; set; }
        public List<CaptureLine>? Lines { get; set; }
    }
}
