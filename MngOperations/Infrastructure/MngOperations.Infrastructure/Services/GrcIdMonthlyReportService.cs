using System.Text.Json;
using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Contracts.Notifications;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Monthly internal-audit report: finding owners get their open or closed-this-month findings.
/// GMY occupants get findings they own. If no GMY seat exists, Yonetim receives the fallback notice.
/// </summary>
public sealed class GrcIdMonthlyReportService : IGrcIdMonthlyReportService
{
    public const string NotificationType = "GrcIdMonthly";
    private const int PageLimit = 500;

    private readonly IMngDataGatewayClient _dg;
    private readonly IMngHubNotificationClient _hub;
    private readonly IRequestContext _requestContext;
    private readonly ILogger<GrcIdMonthlyReportService> _logger;

    public GrcIdMonthlyReportService(
        IMngDataGatewayClient dg,
        IMngHubNotificationClient hub,
        IRequestContext requestContext,
        ILogger<GrcIdMonthlyReportService> logger)
    {
        _dg = dg;
        _hub = hub;
        _requestContext = requestContext;
        _logger = logger;
    }

    public async Task<GrcIdMonthlyReportResponse> SendAsync(CancellationToken cancellationToken = default)
    {
        RequireManagerOrAdmin();
        var token = RequireBearerToken();
        var month = DateTime.UtcNow.ToString("yyyy-MM");
        var closedId = await StatusIdAsync("grc_id_bulgu_durumlari", "kapali", token, cancellationToken);
        var findings = await _dg.QueryPageAsync(
            "grc_id_bulgular",
            new Dictionary<string, object?>(),
            $"limit={PageLimit}&expand=false&showHistory=true",
            token,
            cancellationToken);

        var included = findings.Items.Where(row => Include(row, closedId, month)).ToList();
        var result = new GrcIdMonthlyReportResponse { Findings = included.Count };
        var byOwner = included
            .GroupBy(row => WorkItemDataHelper.GetPersonRefId(row, "sahipId") ?? "")
            .Where(group => !string.IsNullOrWhiteSpace(group.Key));

        foreach (var group in byOwner)
        {
            try
            {
                await NotifyAsync(
                    group.Key,
                    "İç denetim aylık rapor",
                    $"{group.Count()} açık veya bu ay kapanan bulgunuz var.",
                    "/apps/grc/id/rapor",
                    token,
                    cancellationToken);
                result.Sent++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                _logger.LogWarning(ex, "GRC ID owner report failed for {OwnerId}", group.Key);
            }
        }

        var gmyIds = await GmyIdsAsync(token, cancellationToken);
        result.GmyFound = gmyIds.Count > 0;
        var audience = gmyIds.Count > 0 ? gmyIds : await YonetimIdsAsync(token, cancellationToken);
        var title = gmyIds.Count > 0 ? "İç denetim GMY raporu" : "İç denetim Yonetim raporu";
        foreach (var userId in audience)
        {
            var owned = included.Where(row =>
                string.Equals(WorkItemDataHelper.GetPersonRefId(row, "sahipId"), userId, StringComparison.OrdinalIgnoreCase)).ToList();
            var message = gmyIds.Count > 0
                ? (owned.Count == 0
                    ? "Bu ay size ait açık veya kapanan iç denetim bulgusu yok."
                    : $"{owned.Count} açık veya bu ay kapanan iç denetim bulgunuz var.")
                : $"{included.Count} açık veya bu ay kapanan iç denetim bulgusu var. GMY mevki yok; rapor Yonetim'e düştü.";
            try
            {
                await NotifyAsync(
                    userId,
                    title,
                    message,
                    "/apps/grc/id/rapor",
                    token,
                    cancellationToken);
                result.Sent++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                _logger.LogWarning(ex, "GRC ID GMY report failed for {UserId}", userId);
            }
        }

        _logger.LogInformation(
            "GRC ID monthly report findings={Findings} sent={Sent} failed={Failed} gmy={Gmy}",
            result.Findings,
            result.Sent,
            result.Failed,
            result.GmyFound);

        return result;
    }

    private async Task NotifyAsync(
        string userId,
        string title,
        string message,
        string deepLink,
        string token,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTime.UtcNow;
        await _dg.CreateAsync("op_notifications", new Dictionary<string, object?>
        {
            ["userId"] = userId,
            ["notificationType"] = NotificationType,
            ["title"] = title,
            ["message"] = message,
            ["sourceDataset"] = "grc_id_bulgular",
            ["deepLink"] = deepLink,
            ["isRead"] = false,
            ["createdAt"] = createdAt.ToString("o")
        }, token, cancellationToken);

        await _hub.PushUserNotificationAsync(new UserNotificationPushRequest
        {
            UserId = userId,
            Title = title,
            Message = message,
            NotificationType = NotificationType,
            DeepLink = deepLink,
            Severity = "info",
            CreatedAt = createdAt
        }, cancellationToken);
    }

    private async Task<List<string>> GmyIdsAsync(string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(
            "org_mevkiler",
            new Dictionary<string, object?>(),
            "limit=500&expand=false",
            token,
            cancellationToken);
        var ids = new List<string>();
        foreach (var row in page.Items)
        {
            var name = WorkItemDataHelper.GetString(row, "ad") ?? "";
            if (name.IndexOf("GMY", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            var occupant = WorkItemDataHelper.GetPersonRefId(row, "oturan");
            if (!string.IsNullOrWhiteSpace(occupant) && !ids.Contains(occupant, StringComparer.OrdinalIgnoreCase))
                ids.Add(occupant);
        }
        return ids;
    }

    private async Task<List<string>> YonetimIdsAsync(string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(
            "@users",
            new Dictionary<string, object?>(),
            "limit=500&expand=false",
            token,
            cancellationToken);
        var ids = new List<string>();
        foreach (var row in page.Items)
        {
            if (!HasYonetim(row))
                continue;
            var id = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(id))
                id = WorkItemDataHelper.GetPersonRefId(row, "id") ?? WorkItemDataHelper.GetString(row, "userId") ?? "";
            if (!string.IsNullOrWhiteSpace(id) && !ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                ids.Add(id);
        }
        return ids;
    }

    private static bool HasYonetim(IReadOnlyDictionary<string, object?> row)
    {
        foreach (var key in new[] { "groups", "userGroups", "user_groups", "roles" })
        {
            foreach (var group in WorkItemDataHelper.GetStringList(row, key))
            {
                if (string.Equals(group, "Yonetim", StringComparison.OrdinalIgnoreCase)
                    || group.Contains("Yonetim", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            var single = WorkItemDataHelper.GetString(row, key);
            if (!string.IsNullOrWhiteSpace(single) && single.Contains("Yonetim", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private async Task<string> StatusIdAsync(string dataset, string kod, string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(dataset, new Dictionary<string, object?>(), "limit=20&expand=false", token, cancellationToken);
        foreach (var row in page.Items)
        {
            if (string.Equals(WorkItemDataHelper.GetString(row, "kod"), kod, StringComparison.OrdinalIgnoreCase))
                return WorkItemDataHelper.GetDataId(row);
        }
        return string.Empty;
    }

    private static bool Include(IReadOnlyDictionary<string, object?> row, string closedId, string month)
    {
        var statusId = WorkItemDataHelper.GetPersonRefId(row, "durumId") ?? WorkItemDataHelper.GetString(row, "durumId");
        var closed = !string.IsNullOrWhiteSpace(closedId) && string.Equals(statusId, closedId, StringComparison.OrdinalIgnoreCase);
        if (!closed)
            return true;
        return HistoryThisMonth(row, month);
    }

    private static bool HistoryThisMonth(IReadOnlyDictionary<string, object?> row, string month)
    {
        if (!row.TryGetValue("__history", out var value) || value == null)
            return false;
        if (value is JsonElement el && el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty("timestamp", out var ts)
                    && (ts.GetString() ?? "").StartsWith(month, StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private void RequireManagerOrAdmin()
    {
        if (_requestContext.IsAdmin || _requestContext.IsManager)
            return;

        throw new OperationCoreException(
            "FORBIDDEN",
            "Only domain managers can send GRC reports.",
            "GRC raporunu yalnızca domain yöneticileri gönderebilir.",
            403);
    }

    private string RequireBearerToken()
    {
        if (string.IsNullOrWhiteSpace(_requestContext.BearerToken))
        {
            throw new OperationCoreException(
                "UNAUTHORIZED",
                "Bearer token is required.",
                "Bearer token gerekli.",
                401);
        }

        return _requestContext.BearerToken;
    }
}
