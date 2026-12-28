using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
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
        var context = await BuildContextAsync(sourceType, source, jobType, token, cancellationToken, progress);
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
        var createdIds = new List<string>();
        var skippedDuplicates = new List<string>();
        if (string.Equals(jobType, "kontrolNoktasi", StringComparison.OrdinalIgnoreCase))
        {
            createdDataset = "grc_kontroller";
            (createdIds, skippedDuplicates) = await CreateControlDraftsAsync(sourceType, sourceId, accepted, parsed, token, cancellationToken);
            createdId = createdIds.FirstOrDefault();
        }
        else if (string.Equals(jobType, "duzelticiAksiyon", StringComparison.OrdinalIgnoreCase))
        {
            createdDataset = "grc_ic_aksiyonlar";
            createdId = await CreateActionDraftAsync(sourceType, sourceId, parsed, token, cancellationToken);
            if (!string.IsNullOrWhiteSpace(createdId)) createdIds.Add(createdId);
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
        response.CreatedRecordIds = createdIds;
        response.SkippedDuplicates = skippedDuplicates;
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

    private async Task<(List<string> CreatedIds, List<string> Skipped)> CreateControlDraftsAsync(
        string sourceType,
        string sourceId,
        string acceptedJson,
        Dictionary<string, string> parsed,
        string token,
        CancellationToken cancellationToken)
    {
        var processId = await ResolveProcessIdAsync(sourceType, sourceId, token, cancellationToken);
        var items = ParseAcceptedItems(acceptedJson, parsed);
        if (items.Count == 0)
        {
            throw new OperationCoreException("BAD_REQUEST", "At least one item is required.", "Kabul için en az bir madde seçin veya öneriyi red edin.", 400);
        }

        var existing = await LoadProcessControlsAsync(processId, token, cancellationToken);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in existing)
        {
            var existingKey = NormalizeName(WorkItemDataHelper.GetString(row, "ad"));
            if (!string.IsNullOrWhiteSpace(existingKey)) seen.Add(existingKey);
        }

        var createdIds = new List<string>();
        var skipped = new List<string>();
        foreach (var item in items)
        {
            var name = FirstNonEmpty(item, "kontrolAd", "baslik")
                ?? FirstNonEmpty(item, "kontrolAciklama", "ozet")
                ?? "Öneri kontrol";
        var key = NormalizeName(name);
        var existingMatch = FindSameControl(existing, name);
        if (existingMatch != null || (!string.IsNullOrWhiteSpace(key) && seen.Contains(key)))
        {
            skipped.Add(DuplicateLabel(existing, name));
            continue;
        }

            var description = FirstNonEmpty(item, "kontrolAciklama", "ozet", "aksiyonAciklama") ?? "";
            var created = await _dg.CreateAsync("grc_kontroller", new Dictionary<string, object?>
            {
                ["ad"] = Trim(name, 160),
                ["aciklama"] = Trim(description, 500),
                ["surecId"] = processId,
                ["seviye"] = "birinci",
                ["durum"] = "taslak",
                ["sahipId"] = _requestContext.MngPersonId ?? _requestContext.UserId
            }, token, cancellationToken);
            var createdId = WorkItemDataHelper.GetDataId(created);
            if (!string.IsNullOrWhiteSpace(createdId)) createdIds.Add(createdId);
            if (!string.IsNullOrWhiteSpace(key)) seen.Add(key);
            seen.Add(NormalizeName(Trim(name, 160)));
            existing.Add(new Dictionary<string, object?>
            {
                ["ad"] = Trim(name, 160),
                ["kod"] = ""
            });
        }

        if (createdIds.Count == 0)
        {
            throw new OperationCoreException(
                "BAD_REQUEST",
                "Accepted items already exist as controls.",
                "Seçilen maddeler mevcut kontrollerle aynı. Yeni taslak açılmadı.",
                400);
        }

        return (createdIds, skipped);
    }

    private async Task<List<Dictionary<string, object?>>> LoadProcessControlsAsync(
        string processId,
        string token,
        CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync("grc_kontroller", new Dictionary<string, object?>(), "limit=500&expand=false", token, cancellationToken);
        return page.Items.Where(item => SameId(item, "surecId", processId)).ToList();
    }

    private static Dictionary<string, object?>? FindSameControl(List<Dictionary<string, object?>> existing, string name)
    {
        var key = NormalizeName(name);
        if (string.IsNullOrWhiteSpace(key)) return null;
        return existing.FirstOrDefault(row =>
        {
            var kod = WorkItemDataHelper.GetString(row, "kod") ?? "";
            var ad = WorkItemDataHelper.GetString(row, "ad") ?? "";
            return NormalizeName(ad) == key
                || NormalizeName(kod) == key
                || NormalizeName($"{kod} {ad}") == key;
        });
    }

    private static string DuplicateLabel(List<Dictionary<string, object?>> existing, string name)
    {
        var match = FindSameControl(existing, name);
        if (match == null) return name.Trim();
        var kod = WorkItemDataHelper.GetString(match, "kod") ?? "";
        var ad = WorkItemDataHelper.GetString(match, "ad") ?? name;
        return string.IsNullOrWhiteSpace(kod) ? ad.Trim() : $"{kod} {ad}".Trim();
    }

    private static string NormalizeName(string? value)
    {
        var text = Regex.Replace((value ?? "").Trim(), @"\s+", " ");
        return text.ToLower(CultureInfo.GetCultureInfo("tr-TR"));
    }

    private async Task<string> ResolveProcessIdAsync(
        string sourceType,
        string sourceId,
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
        return processId;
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
        string jobType,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress = null)
    {
        var openFindingsOnly = string.Equals(jobType, "eksiklikRaporu", StringComparison.OrdinalIgnoreCase);
        var closedFindingId = openFindingsOnly ? await ClosedFindingStatusIdAsync(token, cancellationToken) : "";
        var lines = new List<string>
        {
            $"Kaynak türü: {sourceType}",
            Compact(source)
        };

        if (sourceType == "surec")
        {
            var processId = WorkItemDataHelper.GetDataId(source);
            var controls = await _dg.QueryPageAsync("grc_kontroller", new Dictionary<string, object?>(), "limit=200&expand=false", token, cancellationToken);
            var processControls = controls.Items.Where(item => SameId(item, "surecId", processId)).Take(12).ToList();
            foreach (var row in processControls)
            {
                lines.Add("Kontrol: " + Compact(row));
            }
            await ReportAsync(progress, $"Sürece bağlı kontroller bağlama eklendi: {processControls.Count}.", cancellationToken);
            await AppendProcessFindingsAsync(lines, processId, openFindingsOnly, closedFindingId, token, cancellationToken, progress);
            await AppendProcessRisksAsync(lines, processId, token, cancellationToken, progress);
            await AppendProcessFlowAsync(lines, processId, processControls, token, cancellationToken, progress);
            await AppendProcessDocumentsAsync(lines, source, token, cancellationToken, progress);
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

        if (sourceType != "bulgu" && sourceType != "surec")
        {
            var findings = await _dg.QueryPageAsync("grc_ic_bulgular", new Dictionary<string, object?>(), "limit=20&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in findings.Items.Where(item => !openFindingsOnly || IsOpenFinding(item, closedFindingId)).Take(8))
            {
                lines.Add("Bulgu: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"İç kontrol bulguları bağlama eklendi: {added}.", cancellationToken);
        }

        return string.Join("\n", lines);
    }

    private async Task AppendProcessFindingsAsync(
        List<string> lines,
        string processId,
        bool openOnly,
        string closedFindingId,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress)
    {
        try
        {
            var findings = await _dg.QueryPageAsync("grc_ic_bulgular", new Dictionary<string, object?>(), "limit=200&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in findings.Items.Where(item => SameId(item, "surecId", processId) && (!openOnly || IsOpenFinding(item, closedFindingId))).Take(12))
            {
                lines.Add("Bulgu: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, openOnly
                ? $"Bu sürece ait açık bulgular bağlama eklendi: {added}."
                : $"Bu sürece ait bulgular bağlama eklendi: {added}.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI process finding context skipped");
            await ReportAsync(progress, "Süreç bulguları okunamadı, bu adım atlandı.", cancellationToken);
        }
    }

    private async Task AppendProcessRisksAsync(
        List<string> lines,
        string processId,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress)
    {
        try
        {
            var risks = await _dg.QueryPageAsync("grc_riskler", new Dictionary<string, object?>(), "limit=200&expand=false", token, cancellationToken);
            var added = 0;
            foreach (var row in risks.Items.Where(item => SameId(item, "surecId", processId)).Take(12))
            {
                lines.Add("Risk: " + Compact(row));
                added++;
            }
            await ReportAsync(progress, $"Bu sürece ait riskler bağlama eklendi: {added}.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI process risk context skipped");
            await ReportAsync(progress, "Süreç riskleri okunamadı, bu adım atlandı.", cancellationToken);
        }
    }

    private async Task AppendProcessFlowAsync(
        List<string> lines,
        string processId,
        List<Dictionary<string, object?>> controls,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress)
    {
        try
        {
            var drawings = await _dg.QueryPageAsync("grc_surec_cizimleri", new Dictionary<string, object?>(), "limit=200&expand=false", token, cancellationToken);
            var rows = drawings.Items.Where(item => SameId(item, "surecId", processId)).ToList();
            var chosen = rows
                .Where(item => string.Equals(WorkItemDataHelper.GetString(item, "durum"), "yayinda", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => WorkItemDataHelper.GetString(item, "surum") ?? "")
                .FirstOrDefault()
                ?? rows.OrderByDescending(item => WorkItemDataHelper.GetString(item, "surum") ?? "").FirstOrDefault();
            if (chosen == null)
            {
                await ReportAsync(progress, "Süreç çizimi yok, adım adları atlandı.", cancellationToken);
                return;
            }

            var json = WorkItemDataHelper.GetString(chosen, "cizimJson") ?? "";
            var added = 0;
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
            {
                foreach (var node in nodes.EnumerateArray().Take(20))
                {
                    if (node.ValueKind != JsonValueKind.Object) continue;
                    var label = ReadString(node, "label");
                    if (string.IsNullOrWhiteSpace(label)) continue;
                    var parts = new List<string> { $"ad={Trim(label, 120)}" };
                    var kind = ReadString(node, "kind");
                    if (!string.IsNullOrWhiteSpace(kind)) parts.Add($"tur={kind}");
                    var kontrolId = ReadString(node, "kontrolId");
                    if (!string.IsNullOrWhiteSpace(kontrolId))
                    {
                        var control = controls.FirstOrDefault(item => SameId(item, "__dataId", kontrolId) || string.Equals(WorkItemDataHelper.GetDataId(item), kontrolId, StringComparison.OrdinalIgnoreCase));
                        var controlName = control == null ? kontrolId : FirstNonEmpty(
                            new Dictionary<string, string>
                            {
                                ["kod"] = WorkItemDataHelper.GetString(control, "kod") ?? "",
                                ["ad"] = WorkItemDataHelper.GetString(control, "ad") ?? ""
                            },
                            "kod",
                            "ad") ?? kontrolId;
                        parts.Add($"kontrol={controlName}");
                    }
                    var bulguId = ReadString(node, "bulguId");
                    if (!string.IsNullOrWhiteSpace(bulguId)) parts.Add($"bulgu={bulguId}");
                    lines.Add("Akış adımı: " + string.Join("; ", parts));
                    added++;
                }
            }
            await ReportAsync(progress, $"Akış adım adları bağlama eklendi: {added}.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI process flow context skipped");
            await ReportAsync(progress, "Akış adımları okunamadı, bu adım atlandı.", cancellationToken);
        }
    }

    private async Task AppendProcessDocumentsAsync(
        List<string> lines,
        Dictionary<string, object?> source,
        string token,
        CancellationToken cancellationToken,
        Func<string, CancellationToken, Task>? progress)
    {
        var code = WorkItemDataHelper.GetString(source, "kod") ?? "";
        if (string.IsNullOrWhiteSpace(code))
        {
            await ReportAsync(progress, "Süreç kodu yok, belge adları atlandı.", cancellationToken);
            return;
        }

        try
        {
            var docsId = await FindFolderIdAsync(null, new[] { "Dökümanlar", "Dokumanlar" }, token, cancellationToken);
            var grcId = string.IsNullOrWhiteSpace(docsId) ? "" : await FindFolderIdAsync(docsId, new[] { "GRC" }, token, cancellationToken);
            var processesId = string.IsNullOrWhiteSpace(grcId) ? "" : await FindFolderIdAsync(grcId, new[] { "Süreçler" }, token, cancellationToken);
            var folderId = string.IsNullOrWhiteSpace(processesId) ? "" : await FindFolderIdAsync(processesId, new[] { code }, token, cancellationToken);
            if (string.IsNullOrWhiteSpace(folderId))
            {
                await ReportAsync(progress, "Süreç klasörü yok, belge adları atlandı.", cancellationToken);
                return;
            }

            var page = await DocumentGetAsync($"api/v1/resources/children?parentId={Uri.EscapeDataString(folderId)}&limit=200", token, cancellationToken);
            var added = 0;
            foreach (var item in ReadDocumentItems(page).Take(20))
            {
                var type = ReadJsonString(item, "type");
                if (string.Equals(type, "folder", StringComparison.OrdinalIgnoreCase)) continue;
                var name = ReadJsonString(item, "title") ?? ReadJsonString(item, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                lines.Add("Belge: " + Trim(name, 160));
                added++;
            }
            await ReportAsync(progress, $"Süreç belge adları bağlama eklendi: {added}.", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI process document context skipped");
            await ReportAsync(progress, "Belge adları okunamadı, bu adım atlandı.", cancellationToken);
        }
    }

    private async Task<string> FindFolderIdAsync(
        string? parentId,
        IReadOnlyList<string> names,
        string token,
        CancellationToken cancellationToken)
    {
        var path = string.IsNullOrWhiteSpace(parentId)
            ? "api/v1/resources/tree/children"
            : $"api/v1/resources/tree/children?parentId={Uri.EscapeDataString(parentId)}";
        var page = await DocumentGetAsync(path, token, cancellationToken);
        foreach (var item in ReadDocumentItems(page))
        {
            var name = ReadJsonString(item, "name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (!names.Any(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))) continue;
            return ReadJsonString(item, "id") ?? "";
        }
        return "";
    }

    private async Task<JsonElement> DocumentGetAsync(string path, string token, CancellationToken cancellationToken)
    {
        var baseUrl = (_settings.WeeklyBriefing.DocumentBaseUrl ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "http://mngdocument:5095";
        var client = _httpClientFactory.CreateClient("MngDocument");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new OperationCoreException("DOCUMENT_FAILED", $"Document {(int)response.StatusCode}: {body}", "Belge listesi alınamadı.", 502);
        }
        return string.IsNullOrWhiteSpace(body) ? default : JsonSerializer.Deserialize<JsonElement>(body);
    }

    private static IEnumerable<JsonElement> ReadDocumentItems(JsonElement json)
    {
        if (json.ValueKind == JsonValueKind.Array) return json.EnumerateArray();
        if (json.ValueKind != JsonValueKind.Object) return Array.Empty<JsonElement>();
        foreach (var key in new[] { "items", "data", "children", "Items" })
        {
            if (json.TryGetProperty(key, out var nested) && nested.ValueKind == JsonValueKind.Array)
                return nested.EnumerateArray();
        }
        return Array.Empty<JsonElement>();
    }

    private static string? ReadJsonString(JsonElement item, string key)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(key, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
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
            "kontrolNoktasi" => "Seçili süreç için yeni kontrol noktası öner. Kayıtlardaki mevcut kontrolleri tekrar önerme.",
            "kontrolUygulamasi" => "Kontrol listesi ve soru taslağı yaz.",
            "sonucDegerlendirme" => "Kontrol veya bulgu sonucunu yorumla.",
            "riskKontrolAnalizi" => "Bağlı risk varsa kontrol ile ilişkisini yorumla.",
            "duzelticiAksiyon" => "Düzeltici aksiyon taslağı yaz.",
            _ => "Açık iç kontrol bulgularından eksiklik raporu özeti yaz. Kapalı bulguyu madde yapma. Açık bulgu yoksa özette bunu söyle; uydurma madde yazma. Rapor süreç sahibine ve üst yönetime bildirilecek iç kontrol çıktısıdır."
        };
        return
            "Sen iç kontrol asistanısın. Yalnız verilen kayıtlara dayan. Kayıt açma. Türkçe yaz. " +
            "Yanıtın yalnızca JSON olsun. Alanlar: baslik, ozet, maddeler (dizi). " +
            "Her madde yalnız şu alanları taşır: kontrolAd, kontrolAciklama, aksiyonAciklama, rapor. " +
            "maddeno, maddetext veya başka alan adı kullanma.\n" +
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
            throw new OperationCoreException("NOT_FOUND", $"Status {kod} not found.", "Durum kaydı yok.", 404);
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
            return CanonicalizeSuggestion(doc.RootElement);
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { baslik = "Öneri", ozet = text, maddeler = Array.Empty<string>(), rapor = text });
        }
    }

    private static string CanonicalizeSuggestion(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return root.GetRawText();
        var maddeler = new List<Dictionary<string, string>>();
        if (root.TryGetProperty("maddeler", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in items.EnumerateArray())
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (row.ValueKind == JsonValueKind.String)
                {
                    var text = (row.GetString() ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    map["kontrolAd"] = text;
                    map["kontrolAciklama"] = text;
                }
                else if (row.ValueKind == JsonValueKind.Object)
                {
                    var name = ReadItemName(row);
                    var body = ReadItemText(row);
                    if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(body)) continue;
                    map["kontrolAd"] = (name ?? body ?? "").Trim();
                    map["kontrolAciklama"] = (body ?? name ?? "").Trim();
                    FillIfEmpty(map, "aksiyonAciklama", ReadString(row, "aksiyonAciklama") ?? ReadString(row, "aksiyon") ?? ReadString(row, "onerilenIs"));
                    FillIfEmpty(map, "rapor", ReadString(row, "rapor") ?? ReadString(row, "belgeleme"));
                }
                else continue;
                if (!map.ContainsKey("aksiyonAciklama")) map["aksiyonAciklama"] = "";
                if (!map.ContainsKey("rapor")) map["rapor"] = "";
                maddeler.Add(map);
            }
        }

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["baslik"] = ReadString(root, "baslik") ?? "",
            ["ozet"] = ReadString(root, "ozet") ?? ReadString(root, "rapor") ?? "",
            ["rapor"] = ReadString(root, "rapor") ?? "",
            ["maddeler"] = maddeler
        });
    }

    private async Task<string> ClosedFindingStatusIdAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            return await StatusIdAsync("grc_ic_bulgu_durumlari", "kapali", token, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "GRC AI closed finding status skipped");
            return "";
        }
    }

    private static bool IsOpenFinding(Dictionary<string, object?> row, string closedFindingId)
    {
        if (string.IsNullOrWhiteSpace(closedFindingId)) return true;
        var status = WorkItemDataHelper.GetPersonRefId(row, "durumId") ?? WorkItemDataHelper.GetString(row, "durumId") ?? "";
        return !string.Equals(status, closedFindingId, StringComparison.OrdinalIgnoreCase);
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

    private static List<Dictionary<string, string>> ParseAcceptedItems(string json, Dictionary<string, string> fallback)
    {
        var items = new List<Dictionary<string, string>>();
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("maddeler", out var rows)
                && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in rows.EnumerateArray())
                {
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (row.ValueKind == JsonValueKind.String)
                    {
                        var text = row.GetString() ?? "";
                        if (string.IsNullOrWhiteSpace(text)) continue;
                        map["kontrolAd"] = text.Trim();
                        map["kontrolAciklama"] = text.Trim();
                    }
                    else if (row.ValueKind == JsonValueKind.Object)
                    {
                        FillIfEmpty(map, "kontrolAd", ReadItemName(row));
                        FillIfEmpty(map, "kontrolAciklama", ReadItemText(row));
                        FillIfEmpty(map, "aksiyonAciklama", ReadString(row, "aksiyonAciklama") ?? ReadString(row, "aksiyon") ?? ReadString(row, "onerilenIs"));
                        FillIfEmpty(map, "rapor", ReadString(row, "rapor") ?? ReadString(row, "belgeleme"));
                    }
                    if (map.Values.Any(value => !string.IsNullOrWhiteSpace(value))) items.Add(map);
                }
            }
        }
        catch (JsonException)
        {
            items.Clear();
        }

        if (items.Count == 0 && fallback.Values.Any(value => !string.IsNullOrWhiteSpace(value)))
            items.Add(fallback);
        return items;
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
                FillIfEmpty(map, "kontrolAd", ReadItemName(item));
                FillIfEmpty(map, "kontrolAciklama", ReadItemText(item));
                FillIfEmpty(map, "aksiyonAciklama", ReadString(item, "aksiyonAciklama") ?? ReadString(item, "aksiyon") ?? ReadString(item, "onerilenIs"));
                FillIfEmpty(map, "rapor", ReadString(item, "rapor") ?? ReadString(item, "belgeleme"));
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

    private static string? ReadItemName(JsonElement item)
    {
        var name = ReadString(item, "kontrolAd")
            ?? ReadString(item, "baslik")
            ?? ReadString(item, "ad")
            ?? ReadString(item, "madde")
            ?? ReadString(item, "icerik")
            ?? ReadString(item, "metin")
            ?? ReadString(item, "text")
            ?? ReadString(item, "maddetext")
            ?? ReadString(item, "maddeText");
        if (!string.IsNullOrWhiteSpace(name)) return name;
        var no = ReadString(item, "maddeno") ?? ReadString(item, "maddeNo") ?? ReadNumber(item, "maddeno") ?? ReadNumber(item, "maddeNo");
        return string.IsNullOrWhiteSpace(no) ? null : $"Madde {no.Trim()}";
    }

    private static string? ReadItemText(JsonElement item) =>
        ReadString(item, "kontrolAciklama")
        ?? ReadString(item, "aciklama")
        ?? ReadString(item, "ozet")
        ?? ReadString(item, "icerik")
        ?? ReadString(item, "metin")
        ?? ReadString(item, "text")
        ?? ReadString(item, "maddetext")
        ?? ReadString(item, "maddeText")
        ?? ReadString(item, "madde_text");

    private static string? ReadNumber(JsonElement item, string key)
    {
        if (!item.TryGetProperty(key, out var value)) return null;
        return value.ValueKind == JsonValueKind.Number ? value.ToString() : null;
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
