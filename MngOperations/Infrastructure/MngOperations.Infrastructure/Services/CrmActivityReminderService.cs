using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Crm;
using MngOperations.Application.Contracts.Notifications;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Due CRM activities (nextAt) become one in-app notification for the owner.
/// A later nextAt sends again. The same nextAt does not.
/// </summary>
public sealed class CrmActivityReminderService : ICrmActivityReminderService
{
    public const string NotificationType = "CrmActivityDue";
    private const int PageLimit = 500;
    private const int MessageLimit = 160;

    private readonly IMngDataGatewayClient _dg;
    private readonly IMngHubNotificationClient _hub;
    private readonly IRequestContext _requestContext;
    private readonly ILogger<CrmActivityReminderService> _logger;

    public CrmActivityReminderService(
        IMngDataGatewayClient dg,
        IMngHubNotificationClient hub,
        IRequestContext requestContext,
        ILogger<CrmActivityReminderService> logger)
    {
        _dg = dg;
        _hub = hub;
        _requestContext = requestContext;
        _logger = logger;
    }

    public async Task<CrmActivityReminderScanResponse> ScanAsync(CancellationToken cancellationToken = default)
    {
        RequireManagerOrAdmin();
        var token = RequireBearerToken();
        var now = DateTime.UtcNow;

        var page = await _dg.QueryPageAsync(
            "crm_activities",
            new Dictionary<string, object?>
            {
                ["nextAt"] = new Dictionary<string, object?> { ["$ne"] = null }
            },
            $"limit={PageLimit}&expand=false&sort=nextAt",
            token,
            cancellationToken);

        var result = new CrmActivityReminderScanResponse();
        var owners = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in page.Items)
        {
            var nextAt = AsUtc(WorkItemDataHelper.GetDateTime(row, "nextAt"));
            if (nextAt == null || nextAt > now)
                continue;

            var sentAt = AsUtc(WorkItemDataHelper.GetDateTime(row, "reminderSentAt"));
            if (sentAt != null && sentAt >= nextAt)
                continue;

            result.Due++;
            var activityId = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(activityId))
            {
                result.Failed++;
                continue;
            }

            try
            {
                var accountId = WorkItemDataHelper.GetPersonRefId(row, "accountId");
                var ownerId = await ResolveOwnerAsync(row, owners, token, cancellationToken);
                if (string.IsNullOrWhiteSpace(ownerId))
                {
                    result.SkippedNoOwner++;
                    continue;
                }

                var accountName = await AccountNameAsync(accountId, token, cancellationToken);
                var message = BuildMessage(row, accountName);
                var createdAt = DateTime.UtcNow;
                var deepLink = string.IsNullOrWhiteSpace(accountId)
                    ? "/apps/automated-forms/view/crm-accounts-form"
                    : $"/apps/automated-forms/view/crm-accounts-form?editId={Uri.EscapeDataString(accountId)}";

                await _dg.CreateAsync("op_notifications", new Dictionary<string, object?>
                {
                    ["userId"] = ownerId,
                    ["notificationType"] = NotificationType,
                    ["title"] = "Görüşme hatırlatması",
                    ["message"] = message,
                    ["sourceDataset"] = "crm_activities",
                    ["sourceRecordId"] = activityId,
                    ["deepLink"] = deepLink,
                    ["isRead"] = false,
                    ["createdAt"] = createdAt.ToString("o")
                }, token, cancellationToken);

                await _hub.PushUserNotificationAsync(new UserNotificationPushRequest
                {
                    UserId = ownerId,
                    Title = "Görüşme hatırlatması",
                    Message = message,
                    NotificationType = NotificationType,
                    DeepLink = deepLink,
                    Severity = "info",
                    CreatedAt = createdAt
                }, cancellationToken);

                await _dg.UpdateAsync("crm_activities", activityId, new Dictionary<string, object?>
                {
                    ["reminderSentAt"] = createdAt.ToString("o")
                }, token, cancellationToken);

                result.Sent++;
            }
            catch (Exception ex)
            {
                result.Failed++;
                _logger.LogWarning(ex, "CRM activity reminder failed for {ActivityId}", activityId);
            }
        }

        _logger.LogInformation(
            "CRM activity reminder scan due={Due} sent={Sent} noOwner={Skipped} failed={Failed}",
            result.Due,
            result.Sent,
            result.SkippedNoOwner,
            result.Failed);

        return result;
    }

    private async Task<string?> ResolveOwnerAsync(
        IReadOnlyDictionary<string, object?> activity,
        Dictionary<string, string?> cache,
        string token,
        CancellationToken cancellationToken)
    {
        var opportunityId = WorkItemDataHelper.GetPersonRefId(activity, "opportunityId");
        if (!string.IsNullOrWhiteSpace(opportunityId))
        {
            var owner = await OwnerOfAsync("crm_opportunities", opportunityId, cache, token, cancellationToken);
            if (!string.IsNullOrWhiteSpace(owner))
                return owner;
        }

        var accountId = WorkItemDataHelper.GetPersonRefId(activity, "accountId");
        if (string.IsNullOrWhiteSpace(accountId))
            return null;

        return await OwnerOfAsync("crm_accounts", accountId, cache, token, cancellationToken);
    }

    private async Task<string?> OwnerOfAsync(
        string dataset,
        string id,
        Dictionary<string, string?> cache,
        string token,
        CancellationToken cancellationToken)
    {
        var key = dataset + ":" + id;
        if (cache.TryGetValue(key, out var cached))
            return cached;

        var row = await _dg.GetByIdAsync<Dictionary<string, object?>>(dataset, id, token, cancellationToken, expand: false);
        var owner = row == null ? null : WorkItemDataHelper.GetPersonRefId(row, "owner");
        cache[key] = string.IsNullOrWhiteSpace(owner) ? null : owner;
        return cache[key];
    }

    private async Task<string?> AccountNameAsync(string? accountId, string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return null;

        var row = await _dg.GetByIdAsync<Dictionary<string, object?>>("crm_accounts", accountId, token, cancellationToken, expand: false);
        return row == null ? null : WorkItemDataHelper.GetString(row, "name");
    }

    private static string BuildMessage(IReadOnlyDictionary<string, object?> activity, string? accountName)
    {
        var body = WorkItemDataHelper.GetString(activity, "body")?.Trim() ?? "";
        if (body.Length > MessageLimit)
            body = body[..MessageLimit].TrimEnd() + "…";

        if (string.IsNullOrWhiteSpace(accountName))
            return string.IsNullOrWhiteSpace(body) ? "Sonraki tarih geldi." : body;

        return string.IsNullOrWhiteSpace(body) ? accountName : $"{accountName}: {body}";
    }

    private static DateTime? AsUtc(DateTime? value)
    {
        if (value == null)
            return null;
        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private void RequireManagerOrAdmin()
    {
        if (_requestContext.IsAdmin || _requestContext.IsManager)
            return;

        throw new OperationCoreException(
            "FORBIDDEN",
            "Only domain managers can scan CRM reminders.",
            "CRM hatırlatmasını yalnızca domain yöneticileri tarayabilir.",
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
