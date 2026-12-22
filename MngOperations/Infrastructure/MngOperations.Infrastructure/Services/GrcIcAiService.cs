using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MngOperations.Application.Configuration;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Internal-control suggestions go through MngLLM. The model never opens a record.
/// Accepting a control or action suggestion writes a draft.
/// </summary>
public sealed class GrcIcAiService : IGrcIcAiService
{
    public const string AiGroup = "GRC İç Kontrol AI";
    private const int MaxGroupSize = 20;
    private static readonly HashSet<string> SourceTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "surec", "kontrol", "risk", "bulgu"
    };
    private static readonly HashSet<string> JobTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "kontrolNoktasi", "kontrolUygulamasi", "sonucDegerlendirme",
        "riskKontrolAnalizi", "duzelticiAksiyon", "eksiklikRaporu"
    };

    private readonly IMngDataGatewayClient _dg;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRequestContext _requestContext;
    private readonly MngOperationsSettings _settings;
    private readonly ILogger<GrcIcAiService> _logger;

    public GrcIcAiService(
        IMngDataGatewayClient dg,
        IHttpClientFactory httpClientFactory,
        IRequestContext requestContext,
        IOptions<MngOperationsSettings> settings,
        ILogger<GrcIcAiService> logger)
    {
        _dg = dg;
        _httpClientFactory = httpClientFactory;
        _requestContext = requestContext;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<GrcIcAiSuggestionResponse> SuggestAsync(
        GrcIcAiSuggestRequest request,
        CancellationToken cancellationToken = default,
        Func<string, CancellationToken, Task>? progress = null)
    {
        await ReportAsync(progress, "Yetki kontrol ediliyor.", cancellationToken);
        RequireAiAccess();
        var token = RequireBearerToken();
        await ReportAsync(progress, "GRC İç Kontrol AI grup limiti kontrol ediliyor.", cancellationToken);
        await EnsureGroupLimitAsync(token, cancellationToken);

        var sourceType = (request.KaynakTuru ?? "").Trim();
        var sourceId = (request.KaynakId ?? "").Trim();
        var jobType = (request.IsTuru ?? "").Trim();
        if (!SourceTypes.Contains(sourceType) || string.IsNullOrWhiteSpace(sourceId) || !JobTypes.Contains(jobType))
        {
            throw new OperationCoreException("BAD_REQUEST", "Source and job type are required.", "Kaynak ve iş türü gerekli.", 400);
        }

        await ReportAsync(progress, $"Kaynak okunuyor: {SourceLabel(sourceType)}.", cancellationToken);
        var source = await LoadSourceAsync(sourceType, sourceId, token, cancellationToken);
        if (source == null)
        {
            throw new OperationCoreException("NOT_FOUND", "Source record not found.", "Kaynak kayıt bulunamadı.", 404);
        }

        var sourceName = FirstNonEmpty(
            new Dictionary<string, string>
            {
                ["kod"] = WorkItemDataHelper.GetString(source, "kod") ?? "",
                ["ad"] = WorkItemDataHelper.GetString(source, "ad") ?? WorkItemDataHelper.GetString(source, "tanim") ?? ""
            },
            "kod",
            "ad") ?? sourceId;
        await ReportAsync(progress, $"Kaynak bulundu: {sourceName}.", cancellationToken);
        await ReportAsync(progress, $"İş seçildi: {JobLabel(jobType)}.", cancellationToken);

        await ReportAsync(progress, "Bağlam hazırlanıyor. Model yalnız bu kayıtlara bakacak.", cancellationToken);
        var context = await BuildContextAsync(sourceType, source, token, cancellationToken, progress);
        var contextLines = context.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
        await ReportAsync(progress, $"Bağlam hazır: {contextLines} satır.", cancellationToken);

        var prompt = BuildPrompt(jobType, sourceType, context);
        await ReportAsync(progress, $"İstem hazırlandı ({prompt.Length} karakter).", cancellationToken);
        await ReportAsync(progress, "MngLLM üzerinden qwen2.5:7b çağrılıyor. Bu adım sürebilir.", cancellationToken);
        var started = DateTime.UtcNow;
        var raw = await GenerateWithHeartbeatAsync(prompt, token, progress, cancellationToken);
        var elapsed = DateTime.UtcNow - started;
        await ReportAsync(progress, $"Model yanıtı alındı ({elapsed.TotalSeconds:0.0} sn, {raw.Length} karakter).", cancellationToken);

        var json = NormalizeJson(raw);
        await ReportAsync(progress, "Model yanıtı JSON olarak düzenlendi.", cancellationToken);
        await ReportAsync(progress, "Öneri kaydı yazılıyor. Durum: bekliyor. Model kayıt açmaz.", cancellationToken);

        await _dg.CreateAsync("grc_ic_ai_oneriler", new Dictionary<string, object?>
        {
            ["kaynakTuru"] = sourceType,
            ["kaynakId"] = sourceId,
            ["isTuru"] = jobType,
            ["oneriJson"] = json,
            ["durum"] = "bekliyor"
        }, token, cancellationToken);

        var saved = await FindLatestAsync(sourceType, sourceId, jobType, token, cancellationToken);
        var savedId = saved == null ? "" : WorkItemDataHelper.GetDataId(saved);
        await ReportAsync(progress, string.IsNullOrWhiteSpace(savedId)
            ? "Öneri kaydedildi. Kabul kişiye aittir."
            : $"Öneri kaydedildi: {savedId}. Kabul kişiye aittir.", cancellationToken);
        return ToResponse(saved, json, sourceType, sourceId, jobType);
    }

    public async Task<GrcIcAiSuggestionResponse> AcceptAsync(GrcIcAiDecisionRequest request, CancellationToken cancellationToken = default)
    {
        RequireAiAccess();
        var token = RequireBearerToken();
        var suggestionId = request.OneriId ?? "";
        var row = await LoadSuggestionAsync(suggestionId, token, cancellationToken);
        var jobType = WorkItemDataHelper.GetString(row, "isTuru") ?? "";
        var sourceType = WorkItemDataHelper.GetString(row, "kaynakTuru") ?? "";
        var sourceId = WorkItemDataHelper.GetString(row, "kaynakId") ?? "";
        var original = WorkItemDataHelper.GetString(row, "oneriJson") ?? "{}";
        var accepted = string.IsNullOrWhiteSpace(request.KabulJson) ? original : NormalizeJson(request.KabulJson);
        EnsureAcceptable(accepted);
        var parsed = ParseAccepted(accepted);

        string? createdId = null;
        string? createdDataset = null;
        if (string.Equals(jobType, "kontrolNoktasi", StringComparison.OrdinalIgnoreCase))
        {
            createdDataset = "grc_kontroller";
            createdId = await CreateControlDraftAsync(sourceType, sourceId, parsed, token, cancellationToken);
        }
        else if (string.Equals(jobType, "duzelticiAksiyon", StringComparison.OrdinalIgnoreCase))
        {
            createdDataset = "grc_ic_aksiyonlar";
            createdId = await CreateActionDraftAsync(sourceType, sourceId, parsed, token, cancellationToken);
        }

        await _dg.UpdateAsync("grc_ic_ai_oneriler", suggestionId, new Dictionary<string, object?>
        {
            ["durum"] = "kabul",
            ["kabulJson"] = accepted,
            ["kabulEdenId"] = _requestContext.MngPersonId ?? _requestContext.UserId,
            ["kabulZamani"] = DateTime.UtcNow.ToString("o")
        }, token, cancellationToken);

        var response = ToResponse(row, original, sourceType, sourceId, jobType);
        response.Durum = "kabul";
        response.KabulJson = accepted;
        response.CreatedRecordId = createdId;
        response.CreatedDataset = createdDataset;
        return response;
    }

    public async Task<GrcIcAiSuggestionResponse> RejectAsync(string suggestionId, CancellationToken cancellationToken = default)
    {
        RequireAiAccess();
        var token = RequireBearerToken();
        var row = await LoadSuggestionAsync(suggestionId, token, cancellationToken);
        await _dg.UpdateAsync("grc_ic_ai_oneriler", suggestionId, new Dictionary<string, object?>
        {
            ["durum"] = "red",
            ["kabulEdenId"] = _requestContext.MngPersonId ?? _requestContext.UserId,
            ["kabulZamani"] = DateTime.UtcNow.ToString("o")
        }, token, cancellationToken);
        var response = ToResponse(
            row,
            WorkItemDataHelper.GetString(row, "oneriJson") ?? "{}",
            WorkItemDataHelper.GetString(row, "kaynakTuru") ?? "",
            WorkItemDataHelper.GetString(row, "kaynakId") ?? "",
            WorkItemDataHelper.GetString(row, "isTuru") ?? "");
        response.Durum = "red";
        return response;
    }

    private async Task<string?> CreateControlDraftAsync(
        string sourceType,
        string sourceId,
        Dictionary<string, string> parsed,
        string token,
        CancellationToken cancellationToken)
    {
        var processId = sourceType == "surec" ? sourceId : "";
        if (sourceType == "kontrol")
        {
            var control = await _dg.GetByIdAsync<Dictionary<string, object?>>("grc_kontroller", sourceId, token, cancellationToken, false);
            processId = control == null ? "" : WorkItemDataHelper.GetPersonRefId(control, "surecId") ?? WorkItemDataHelper.GetString(control, "surecId") ?? "";
        }
        if (sourceType == "bulgu")
        {
            var finding = await _dg.GetByIdAsync<Dictionary<string, object?>>("grc_ic_bulgular", sourceId, token, cancellationToken, false);
            processId = finding == null ? "" : WorkItemDataHelper.GetPersonRefId(finding, "surecId") ?? WorkItemDataHelper.GetString(finding, "surecId") ?? "";
        }
        if (string.IsNullOrWhiteSpace(processId))
        {
            throw new OperationCoreException("BAD_REQUEST", "Control suggestion needs a process.", "Kontrol önerisi için süreç gerekli.", 400);
        }

        var name = FirstNonEmpty(parsed, "kontrolAd", "baslik") ?? "Öneri kontrol";
        var description = FirstNonEmpty(parsed, "kontrolAciklama", "ozet") ?? "";
        var created = await _dg.CreateAsync("grc_kontroller", new Dictionary<string, object?>
        {
            ["ad"] = Trim(name, 160),
            ["aciklama"] = Trim(description, 500),
            ["surecId"] = processId,
            ["seviye"] = "birinci",
            ["durum"] = "taslak",
            ["sahipId"] = _requestContext.MngPersonId ?? _requestContext.UserId
        }, token, cancellationToken);
        return WorkItemDataHelper.GetDataId(created);
    }

    private async Task<string?> CreateActionDraftAsync(
        string sourceType,
        string sourceId,
        Dictionary<string, string> parsed,
        string token,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(sourceType, "bulgu", StringComparison.OrdinalIgnoreCase))
        {
            throw new OperationCoreException("BAD_REQUEST", "Action suggestion needs a finding.", "Aksiyon önerisi için bulgu gerekli.", 400);
        }

        var openId = await StatusIdAsync("grc_ic_aksiyon_durumlari", "acik", token, cancellationToken);
        var description = FirstNonEmpty(parsed, "aksiyonAciklama", "ozet", "baslik") ?? "Öneri aksiyon";
        var created = await _dg.CreateAsync("grc_ic_aksiyonlar", new Dictionary<string, object?>
        {
            ["bulguId"] = sourceId,
            ["aciklama"] = Trim(description, 2000),
            ["sorumluId"] = _requestContext.MngPersonId ?? _requestContext.UserId,
            ["durumId"] = openId,
            ["gecikmeli"] = false,
            ["kanitIds"] = Array.Empty<string>()
        }, token, cancellationToken);
        return WorkItemDataHelper.GetDataId(created);
    }

    private async Task<Dictionary<string, object?>?> LoadSourceAsync(string sourceType, string sourceId, string token, CancellationToken cancellationToken)
    {
        var dataset = sourceType switch
        {
            "surec" => "grc_surecler",
            "kontrol" => "grc_kontroller",
            "risk" => "grc_riskler",
            _ => "grc_ic_bulgular"
        };
        return await _dg.GetByIdAsync<Dictionary<string, object?>>(dataset, sourceId, token, cancellationToken, true);
    }

    private async Task<string> BuildContextAsync(
        string sourceType,
        Dictionary<string, object?> source,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress = null)
    {
        var lines = new List<string>
        {
            $"Kaynak türü: {sourceType}",
            Compact(source)
        };

        if (sourceType == "surec")
        {
            var processId = WorkItemDataHelper.GetDataId(source);
            var controls = await _dg.QueryPageAsync("grc_kontroller", new Dictionary<string, object?>(), "limit=50&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in controls.Items.Where(item => SameId(item, "surecId", processId)).Take(12))
            {
                lines.Add("Kontrol: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"Sürece bağlı kontroller bağlama eklendi: {added}.", cancellationToken);
        }
        else if (sourceType == "kontrol")
        {
            var processId = WorkItemDataHelper.GetPersonRefId(source, "surecId") ?? WorkItemDataHelper.GetString(source, "surecId");
            if (!string.IsNullOrWhiteSpace(processId))
            {
                var process = await _dg.GetByIdAsync<Dictionary<string, object?>>("grc_surecler", processId, token, cancellationToken, false);
                if (process != null)
                {
                    lines.Add("Süreç: " + Compact(process));
                    await ReportAsync(progress, "Bağlı süreç bağlama eklendi.", cancellationToken);
                }
            }
            await AppendRisksAsync(lines, token, cancellationToken, progress);
        }
        else if (sourceType == "bulgu")
        {
            var findingId = WorkItemDataHelper.GetDataId(source);
            var actions = await _dg.QueryPageAsync("grc_ic_aksiyonlar", new Dictionary<string, object?>(), "limit=50&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in actions.Items.Where(item => SameId(item, "bulguId", findingId)).Take(12))
            {
                lines.Add("Aksiyon: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"Bulgu aksiyonları bağlama eklendi: {added}.", cancellationToken);
            await AppendRisksAsync(lines, token, cancellationToken, progress);
        }
        else if (sourceType == "risk")
        {
            await AppendRisksAsync(lines, token, cancellationToken, progress);
        }

        if (sourceType != "bulgu")
        {
            var findings = await _dg.QueryPageAsync("grc_ic_bulgular", new Dictionary<string, object?>(), "limit=20&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in findings.Items.Take(8))
            {
                lines.Add("Bulgu: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"İç kontrol bulguları bağlama eklendi: {added}.", cancellationToken);
        }

        return string.Join("\n", lines);
    }

    private async Task AppendRisksAsync(
        List<string> lines,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress = null)
    {
        try
        {
            var risks = await _dg.QueryPageAsync("grc_riskler", new Dictionary<string, object?>(), "limit=10&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in risks.Items)
            {
                lines.Add("Risk: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"Risk kayıtları bağlama eklendi: {added}.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI risk context skipped");
            await ReportAsync(progress, "Risk bağlamı okunamadı, bu adım atlandı.", cancellationToken);
        }
    }

    private static async Task ReportAsync(
        Func<string, CancellationToken, Task>? progress,
        string message,
        CancellationToken cancellationToken)
    {
        if (progress == null) return;
        await progress(message, cancellationToken);
    }

    private static string SourceLabel(string sourceType) => sourceType switch
    {
        "surec" => "süreç",
        "kontrol" => "kontrol",
        "risk" => "risk",
        "bulgu" => "bulgu",
        _ => sourceType
    };

    private static string JobLabel(string jobType) => jobType switch
    {
        "kontrolNoktasi" => "Kontrol noktası",
        "kontrolUygulamasi" => "Kontrol uygulaması",
        "sonucDegerlendirme" => "Sonuç değerlendirme",
        "riskKontrolAnalizi" => "Risk / kontrol analizi",
        "duzelticiAksiyon" => "Düzeltici aksiyon",
        "eksiklikRaporu" => "Eksiklik raporu",
        _ => jobType
    };

    private static string BuildPrompt(string jobType, string sourceType, string context)
    {
        var job = jobType switch
        {
            "kontrolNoktasi" => "Seçili süreç için yeni kontrol noktası öner.",
            "kontrolUygulamasi" => "Kontrol listesi ve soru taslağı yaz.",
            "sonucDegerlendirme" => "Kontrol veya bulgu sonucunu yorumla.",
            "riskKontrolAnalizi" => "Bağlı risk varsa kontrol ile ilişkisini yorumla.",
            "duzelticiAksiyon" => "Düzeltici aksiyon taslağı yaz.",
            _ => "Açık bulgulardan eksiklik raporu özeti yaz."
        };
        return
            "Sen iç kontrol asistanısın. Yalnız verilen kayıtlara dayan. Kayıt açma. Türkçe yaz. " +
            "Yanıtın yalnızca JSON olsun. Alanlar: baslik, ozet, maddeler (dizi), kontrolAd, kontrolAciklama, aksiyonAciklama, rapor.\n" +
            $"İş: {job}\nKaynak: {sourceType}\nKayıtlar:\n{context}";
    }

    private async Task<string> GenerateWithHeartbeatAsync(
        string prompt,
        string token,
        Func<string, CancellationToken, Task>? progress,
        CancellationToken cancellationToken)
    {
        var generateTask = GenerateAsync(prompt, token, cancellationToken);
        var waited = TimeSpan.Zero;
        while (!generateTask.IsCompleted)
        {
            var delayTask = Task.Delay(TimeSpan.FromSeconds(15), cancellationToken);
            var finished = await Task.WhenAny(generateTask, delayTask);
            if (finished != generateTask)
            {
                waited += TimeSpan.FromSeconds(15);
                await ReportAsync(progress, $"Model yanıtı bekleniyor ({waited.TotalSeconds:0} sn).", cancellationToken);
            }
        }

        return await generateTask;
    }

    private async Task<string> GenerateAsync(string prompt, string token, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient("MngLLM");
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/llm/generate");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new { prompt, jsonMode = true, model = "qwen2.5:7b" });
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new OperationCoreException("LLM_FAILED", $"MngLLM {(int)response.StatusCode}: {body}", "Öneri üretilemedi.", 502);
        }

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
        if (doc.RootElement.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            return text.GetString() ?? "";
        if (doc.RootElement.TryGetProperty("Text", out var textAlt) && textAlt.ValueKind == JsonValueKind.String)
            return textAlt.GetString() ?? "";
        return body;
    }

    private async Task EnsureGroupLimitAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            var baseUrl = (_settings.Actors.MngKeeper ?? "").Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                _logger.LogInformation("GRC AI group size check skipped: Keeper address missing");
                return;
            }

            var client = _httpClientFactory.CreateClient("MngKeeper");
            using var groupsRequest = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/Group?page=1&pageSize=200");
            groupsRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var groupsResponse = await client.SendAsync(groupsRequest, cancellationToken);
            if (!groupsResponse.IsSuccessStatusCode) return;
            var groupsJson = await groupsResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            var groupId = FindGroupId(groupsJson, AiGroup);
            if (string.IsNullOrWhiteSpace(groupId)) return;

            using var usersRequest = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/User?page=1&pageSize=50&groupId={Uri.EscapeDataString(groupId)}");
            usersRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var usersResponse = await client.SendAsync(usersRequest, cancellationToken);
            if (!usersResponse.IsSuccessStatusCode) return;
            var usersJson = await usersResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
            var count = CountItems(usersJson);
            if (count > MaxGroupSize)
            {
                throw new OperationCoreException("FORBIDDEN", "AI group exceeds 20 members.", "GRC İç Kontrol AI grubu 20 kişiyi aşamaz.", 403);
            }
        }
        catch (OperationCoreException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI group size check skipped");
        }
    }

    private async Task<Dictionary<string, object?>> LoadSuggestionAsync(string suggestionId, string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(suggestionId))
            throw new OperationCoreException("BAD_REQUEST", "Suggestion id is required.", "Öneri kimliği gerekli.", 400);
        var row = await _dg.GetByIdAsync<Dictionary<string, object?>>("grc_ic_ai_oneriler", suggestionId, token, cancellationToken, false);
        if (row == null)
            throw new OperationCoreException("NOT_FOUND", "Suggestion not found.", "Öneri bulunamadı.", 404);
        return row;
    }

    private async Task<Dictionary<string, object?>?> FindLatestAsync(string sourceType, string sourceId, string jobType, string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(
            "grc_ic_ai_oneriler",
            new Dictionary<string, object?> { ["kaynakId"] = sourceId, ["isTuru"] = jobType },
            "limit=20&expand=false",
            token,
            cancellationToken);
        return page.Items.LastOrDefault(row =>
            string.Equals(WorkItemDataHelper.GetString(row, "kaynakTuru"), sourceType, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> StatusIdAsync(string dataset, string kod, string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(dataset, new Dictionary<string, object?>(), "limit=20&expand=false", token, cancellationToken);
        var id = page.Items
            .Where(row => string.Equals(WorkItemDataHelper.GetString(row, "kod"), kod, StringComparison.OrdinalIgnoreCase))
            .Select(WorkItemDataHelper.GetDataId)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        if (string.IsNullOrWhiteSpace(id))
            throw new OperationCoreException("NOT_FOUND", $"Status {kod} not found.", "Açık aksiyon durumu yok.", 404);
        return id;
    }

    private void RequireAiAccess()
    {
        if (_requestContext.IsAdmin)
            return;
        if (_requestContext.UserGroups.Any(group =>
                string.Equals(group, "Yonetim", StringComparison.OrdinalIgnoreCase)
                || string.Equals(group, AiGroup, StringComparison.OrdinalIgnoreCase)
                || string.Equals(group, "admins", StringComparison.OrdinalIgnoreCase)))
            return;
        throw new OperationCoreException("FORBIDDEN", "AI panel is limited to the AI group.", "Öneri panelini GRC İç Kontrol AI grubu görür.", 403);
    }

    private string RequireBearerToken()
    {
        if (string.IsNullOrWhiteSpace(_requestContext.BearerToken))
            throw new OperationCoreException("UNAUTHORIZED", "Bearer token is required.", "Bearer token gerekli.", 401);
        return _requestContext.BearerToken;
    }

    private static GrcIcAiSuggestionResponse ToResponse(
        Dictionary<string, object?>? row,
        string json,
        string sourceType,
        string sourceId,
        string jobType)
    {
        return new GrcIcAiSuggestionResponse
        {
            Id = row == null ? "" : WorkItemDataHelper.GetDataId(row),
            KaynakTuru = sourceType,
            KaynakId = sourceId,
            IsTuru = jobType,
            OneriJson = json,
            KabulJson = row == null ? null : WorkItemDataHelper.GetString(row, "kabulJson"),
            Durum = row == null ? "bekliyor" : WorkItemDataHelper.GetString(row, "durum") ?? "bekliyor"
        };
    }

    private static string NormalizeJson(string raw)
    {
        var text = (raw ?? "").Trim();
        if (text.StartsWith("```"))
        {
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            if (start >= 0 && end > start)
                text = text[start..(end + 1)];
        }
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { baslik = "Öneri", ozet = text, maddeler = Array.Empty<string>(), rapor = text });
        }
    }

    private static Dictionary<string, string> ParseObject(string json)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return map;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                map[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString() ?? ""
                    : prop.Value.ToString();
            }
        }
        catch (JsonException)
        {
            map["ozet"] = json;
        }
        return map;
    }

    private static Dictionary<string, string> ParseAccepted(string json)
    {
        var map = ParseObject(json);
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return map;
            if (!doc.RootElement.TryGetProperty("maddeler", out var items) || items.ValueKind != JsonValueKind.Array)
                return map;
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    FillIfEmpty(map, "kontrolAciklama", item.GetString());
                    FillIfEmpty(map, "aksiyonAciklama", item.GetString());
                    break;
                }
                if (item.ValueKind != JsonValueKind.Object) continue;
                FillIfEmpty(map, "kontrolAd", ReadString(item, "kontrolAd") ?? ReadString(item, "baslik") ?? ReadString(item, "ad"));
                FillIfEmpty(map, "kontrolAciklama", ReadString(item, "kontrolAciklama") ?? ReadString(item, "aciklama") ?? ReadString(item, "ozet"));
                FillIfEmpty(map, "aksiyonAciklama", ReadString(item, "aksiyonAciklama"));
                FillIfEmpty(map, "rapor", ReadString(item, "rapor"));
                break;
            }
        }
        catch (JsonException)
        {
            return map;
        }
        return map;
    }

    private static void EnsureAcceptable(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new OperationCoreException("BAD_REQUEST", "Accepted suggestion is empty.", "Kabul metni boş olamaz.", 400);

            if (doc.RootElement.TryGetProperty("maddeler", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                if (items.GetArrayLength() == 0)
                    throw new OperationCoreException("BAD_REQUEST", "At least one item is required.", "Kabul için en az bir madde seçin veya öneriyi red edin.", 400);
                return;
            }

            var hasText = new[] { "baslik", "ozet", "rapor", "kontrolAd", "kontrolAciklama", "aksiyonAciklama" }
                .Any(key => doc.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()));
            if (!hasText)
                throw new OperationCoreException("BAD_REQUEST", "Accepted suggestion is empty.", "Kabul metni boş olamaz.", 400);
        }
        catch (JsonException)
        {
            throw new OperationCoreException("BAD_REQUEST", "Accepted suggestion is invalid.", "Kabul metni okunamadı.", 400);
        }
    }

    private static void FillIfEmpty(Dictionary<string, string> map, string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (map.TryGetValue(key, out var current) && !string.IsNullOrWhiteSpace(current)) return;
        map[key] = value.Trim();
    }

    private static string? ReadString(JsonElement item, string key)
    {
        return item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static string Compact(Dictionary<string, object?> row)
    {
        var parts = new List<string>();
        foreach (var key in new[] { "kod", "ad", "ozet", "tanim", "aciklama", "birim", "durum", "saklamaSuresi" })
        {
            var value = WorkItemDataHelper.GetString(row, key);
            if (!string.IsNullOrWhiteSpace(value))
                parts.Add($"{key}={Trim(value, 180)}");
        }
        return string.Join("; ", parts);
    }

    private static string? FirstNonEmpty(Dictionary<string, string> parsed, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (parsed.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }
        return null;
    }

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max];

    private static bool SameId(Dictionary<string, object?> row, string field, string id)
    {
        var value = WorkItemDataHelper.GetPersonRefId(row, field) ?? WorkItemDataHelper.GetString(row, field);
        return !string.IsNullOrWhiteSpace(id) && string.Equals(value, id, StringComparison.OrdinalIgnoreCase);
    }

    private static string? FindGroupId(JsonElement json, string name)
    {
        foreach (var row in EnumerateRows(json))
        {
            if (row.ValueKind != JsonValueKind.Object) continue;
            var rowName = row.TryGetProperty("name", out var n) ? n.GetString() : null;
            if (!string.Equals(rowName, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (row.TryGetProperty("groupId", out var id) && id.ValueKind == JsonValueKind.String) return id.GetString();
            if (row.TryGetProperty("id", out var alt) && alt.ValueKind == JsonValueKind.String) return alt.GetString();
        }
        return null;
    }

    private static int CountItems(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Object && json.TryGetProperty("totalCount", out var total) && total.TryGetInt32(out var parsed))
            return parsed;
        return EnumerateRows(json).Count();
    }

    private static IEnumerable<JsonElement> EnumerateRows(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Array)
            return json.EnumerateArray();
        if (json.ValueKind != JsonValueKind.Object)
            return Array.Empty<JsonElement>();
        foreach (var key in new[] { "data", "items", "groups", "users", "Data", "Items" })
        {
            if (json.TryGetProperty(key, out var nested) && nested.ValueKind == JsonValueKind.Array)
                return nested.EnumerateArray();
        }
        return Array.Empty<JsonElement>();
    }
}
