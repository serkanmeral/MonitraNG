using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Contracts.Notifications;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Open IC actions notify the assignee 7 and 1 days before due, on the due day,
/// the day after delay, then weekly. The same action is not notified twice on one day.
/// </summary>
public sealed class GrcIcReminderService : IGrcIcReminderService
{
    public const string NotificationType = "GrcIcReminder";
    private const int PageLimit = 500;
    private const int MessageLimit = 160;

    private readonly IMngDataGatewayClient _dg;
    private readonly IMngHubNotificationClient _hub;
    private readonly IRequestContext _requestContext;
    private readonly ILogger<GrcIcReminderService> _logger;

    public GrcIcReminderService(
        IMngDataGatewayClient dg,
        IMngHubNotificationClient hub,
        IRequestContext requestContext,
        ILogger<GrcIcReminderService> logger)
    {
        _dg = dg;
        _hub = hub;
        _requestContext = requestContext;
        _logger = logger;
    }

    public async Task<GrcIcReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default)
    {
        RequireManagerOrAdmin();
        var token = RequireBearerToken();
        var today = DateTime.UtcNow.Date;
        var settings = await LoadSettingsAsync(token, cancellationToken);
        var closedActionId = await StatusIdAsync("grc_ic_aksiyon_durumlari", "kapali", token, cancellationToken);

        var page = await _dg.QueryPageAsync(
            "grc_ic_aksiyonlar",
            new Dictionary<string, object?>(),
            $"limit={PageLimit}&expand=false",
            token,
            cancellationToken);

        var result = new GrcIcReminderScanResponse();
        foreach (var row in page.Items)
        {
            result.Scanned++;
            var actionId = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(actionId))
            {
                result.Failed++;
                continue;
            }

            try
            {
                var closed = IsClosed(row, closedActionId);
                var due = WorkItemDataHelper.GetDateTime(row, "hedefTarih")?.Date;
                var late = IsLate(row, closed, due, today);
                if ((WorkItemDataHelper.GetBool(row, "gecikmeli") ?? false) != late)
                {
                    await _dg.UpdateAsync("grc_ic_aksiyonlar", actionId, new Dictionary<string, object?>
                    {
                        ["gecikmeli"] = late
                    }, token, cancellationToken);
                }

                if (closed || due == null)
                {
                    result.Skipped++;
                    continue;
                }

                if (!late && due < today)
                {
                    result.Skipped++;
                    continue;
                }

                var days = (due.Value - today).Days;
                var kind = ReminderKind(days, settings, WorkItemDataHelper.GetString(row, "sonHatirlatma"), today);
                if (kind == null)
                {
                    result.Skipped++;
                    continue;
                }

                result.Due++;
                var ownerId = WorkItemDataHelper.GetPersonRefId(row, "sorumluId");
                if (string.IsNullOrWhiteSpace(ownerId))
                {
                    result.Skipped++;
                    continue;
                }

                var findingId = WorkItemDataHelper.GetPersonRefId(row, "bulguId")
                    ?? WorkItemDataHelper.GetString(row, "bulguId");
                var message = BuildMessage(row, kind, days);
                var createdAt = DateTime.UtcNow;
                var deepLink = string.IsNullOrWhiteSpace(findingId)
                    ? "/apps/grc/ic/bulgularim"
                    : $"/apps/grc/ic/{Uri.EscapeDataString(findingId)}";

                await _dg.CreateAsync("op_notifications", new Dictionary<string, object?>
                {
                    ["userId"] = ownerId,
                    ["notificationType"] = NotificationType,
                    ["title"] = TitleFor(kind),
                    ["message"] = message,
                    ["sourceDataset"] = "grc_ic_aksiyonlar",
                    ["sourceRecordId"] = actionId,
                    ["deepLink"] = deepLink,
                    ["isRead"] = false,
                    ["createdAt"] = createdAt.ToString("o")
                }, token, cancellationToken);

                await _hub.PushUserNotificationAsync(new UserNotificationPushRequest
                {
                    UserId = ownerId,
                    Title = TitleFor(kind),
                    Message = message,
                    NotificationType = NotificationType,
                    DeepLink = deepLink,
                    Severity = kind is "late1" or "week" ? "warning" : "info",
                    CreatedAt = createdAt
                }, cancellationToken);

                await _dg.UpdateAsync("grc_ic_aksiyonlar", actionId, new Dictionary<string, object?>
                {
                    ["sonHatirlatma"] = $"{today:yyyy-MM-dd}|{kind}"
                }, token, cancellationToken);

                result.Sent++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                _logger.LogWarning(ex, "GRC IC reminder failed for {ActionId}", actionId);
            }
        }

        _logger.LogInformation(
            "GRC IC reminder scan scanned={Scanned} due={Due} sent={Sent} skipped={Skipped} failed={Failed}",
            result.Scanned,
            result.Due,
            result.Sent,
            result.Skipped,
            result.Failed);

        return result;
    }

    private async Task<ReminderSettings> LoadSettingsAsync(string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync(
            "grc_ic_bildirim_ayarlari",
            new Dictionary<string, object?>(),
            "limit=5&expand=false",
            token,
            cancellationToken);
        var row = page.Items.FirstOrDefault();
        return new ReminderSettings(
            ReadInt(row, "yaklasanGun1", 7),
            ReadInt(row, "yaklasanGun2", 1),
            WorkItemDataHelper.GetBool(row ?? new Dictionary<string, object?>(), "hedefGunu") ?? true,
            WorkItemDataHelper.GetBool(row ?? new Dictionary<string, object?>(), "gecikmeErtesiGun") ?? true,
            WorkItemDataHelper.GetBool(row ?? new Dictionary<string, object?>(), "gecikmeHaftalik") ?? true);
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

    private static bool IsClosed(IReadOnlyDictionary<string, object?> row, string closedId)
    {
        var statusId = WorkItemDataHelper.GetPersonRefId(row, "durumId") ?? WorkItemDataHelper.GetString(row, "durumId");
        return !string.IsNullOrWhiteSpace(closedId) && string.Equals(statusId, closedId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLate(IReadOnlyDictionary<string, object?> row, bool closed, DateTime? due, DateTime today)
    {
        if (closed)
            return false;
        var overrideDays = ReadOverrideDays(row);
        if (overrideDays != null)
            return overrideDays > 0;
        var reason = WorkItemDataHelper.GetString(row, "gecikmeGerekce");
        if (!string.IsNullOrWhiteSpace(reason))
            return false;
        return due != null && due < today;
    }

    private static int? ReadOverrideDays(IReadOnlyDictionary<string, object?> row)
    {
        if (!row.TryGetValue("gecikmeGun", out var value) || value == null)
            return null;
        if (value is int i)
            return i;
        if (value is long l)
            return (int)l;
        if (value is double d)
            return (int)d;
        return int.TryParse(value.ToString(), out var parsed) ? parsed : null;
    }

    private static string? ReminderKind(int days, ReminderSettings settings, string? last, DateTime today)
    {
        var lastDay = LastDay(last);
        if (lastDay == today)
            return null;

        if (days == settings.Day1)
            return "d" + settings.Day1;
        if (days == settings.Day2)
            return "d" + settings.Day2;
        if (days == 0 && settings.DueDay)
            return "due";
        if (days == -1 && settings.LateNextDay)
            return "late1";
        if (days < -1 && settings.LateWeekly && (lastDay == null || (today - lastDay.Value).Days >= 7))
            return "week";
        return null;
    }

    private static DateTime? LastDay(string? last)
    {
        if (string.IsNullOrWhiteSpace(last) || last.Length < 10)
            return null;
        return DateTime.TryParse(last[..10], out var day) ? day.Date : null;
    }

    private static string TitleFor(string kind) => kind switch
    {
        "due" => "İç kontrol hedef günü",
        "late1" or "week" => "İç kontrol gecikmesi",
        _ => "İç kontrol hatırlatması"
    };

    private static string BuildMessage(IReadOnlyDictionary<string, object?> row, string kind, int days)
    {
        var body = WorkItemDataHelper.GetString(row, "aciklama")?.Trim() ?? "";
        if (body.Length > MessageLimit)
            body = body[..MessageLimit].TrimEnd() + "…";
        var prefix = kind switch
        {
            "due" => "Hedef günü geldi.",
            "late1" => "Hedef tarih dün geçti.",
            "week" => "Aksiyon hâlâ gecikmiş.",
            _ => days == 1 ? "Hedefe 1 gün kaldı." : $"Hedefe {days} gün kaldı."
        };
        return string.IsNullOrWhiteSpace(body) ? prefix : $"{prefix} {body}";
    }

    private static int ReadInt(IReadOnlyDictionary<string, object?>? row, string key, int fallback)
    {
        if (row == null)
            return fallback;
        var raw = WorkItemDataHelper.GetString(row, key);
        return int.TryParse(raw, out var value) ? value : fallback;
    }

    private void RequireManagerOrAdmin()
    {
        if (_requestContext.IsAdmin || _requestContext.IsManager)
            return;

        throw new OperationCoreException(
            "FORBIDDEN",
            "Only domain managers can scan GRC reminders.",
            "GRC hatırlatmasını yalnızca domain yöneticileri tarayabilir.",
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

    private sealed record ReminderSettings(int Day1, int Day2, bool DueDay, bool LateNextDay, bool LateWeekly);
}
