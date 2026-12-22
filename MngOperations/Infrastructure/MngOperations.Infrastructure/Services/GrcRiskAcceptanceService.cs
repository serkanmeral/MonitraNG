using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Grc;
using MngOperations.Application.Contracts.Notifications;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Risk acceptance request notifies the owner's manager. Email goes out when Keeper has an address.
/// </summary>
public sealed class GrcRiskAcceptanceService : IGrcRiskAcceptanceService
{
    public const string NotificationType = "GrcRiskAcceptance";

    private readonly IMngDataGatewayClient _dg;
    private readonly IMngHubNotificationClient _hub;
    private readonly IMngNotifiersClient _mail;
    private readonly IKeeperDirectoryClient _keeper;
    private readonly IRequestContext _requestContext;
    private readonly ILogger<GrcRiskAcceptanceService> _logger;

    public GrcRiskAcceptanceService(
        IMngDataGatewayClient dg,
        IMngHubNotificationClient hub,
        IMngNotifiersClient mail,
        IKeeperDirectoryClient keeper,
        IRequestContext requestContext,
        ILogger<GrcRiskAcceptanceService> logger)
    {
        _dg = dg;
        _hub = hub;
        _mail = mail;
        _keeper = keeper;
        _requestContext = requestContext;
        _logger = logger;
    }

    public async Task<GrcRiskAcceptanceNotifyResponse> NotifyAsync(string riskId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(riskId))
        {
            throw new OperationCoreException("BAD_REQUEST", "Risk id is required.", "Risk kimliği gerekli.", 400);
        }

        var token = RequireBearerToken();
        var risk = await FindRiskAsync(riskId, token, cancellationToken);
        if (risk == null)
        {
            throw new OperationCoreException("NOT_FOUND", "Risk not found.", "Risk bulunamadı.", 404);
        }

        var ownerId = WorkItemDataHelper.GetPersonRefId(risk, "sorumluId");
        var managerId = await ManagerOfAsync(ownerId, token, cancellationToken);
        var result = new GrcRiskAcceptanceNotifyResponse { ManagerFound = !string.IsNullOrWhiteSpace(managerId) };
        if (string.IsNullOrWhiteSpace(managerId))
        {
            _logger.LogInformation("GRC risk acceptance has no manager for {RiskId}", riskId);
            return result;
        }

        var title = "Risk kabul talebi";
        var message = WorkItemDataHelper.GetString(risk, "tanim") ?? "Kabul talebi açıldı.";
        var createdAt = DateTime.UtcNow;
        await _dg.CreateAsync("op_notifications", new Dictionary<string, object?>
        {
            ["userId"] = managerId,
            ["notificationType"] = NotificationType,
            ["title"] = title,
            ["message"] = message,
            ["sourceDataset"] = "grc_riskler",
            ["sourceRecordId"] = riskId,
            ["deepLink"] = "/apps/grc/risk/onay",
            ["isRead"] = false,
            ["createdAt"] = createdAt.ToString("o")
        }, token, cancellationToken);

        await _hub.PushUserNotificationAsync(new UserNotificationPushRequest
        {
            UserId = managerId,
            Title = title,
            Message = message,
            NotificationType = NotificationType,
            DeepLink = "/apps/grc/risk/onay",
            Severity = "warning",
            CreatedAt = createdAt
        }, cancellationToken);
        result.Sent = 1;

        var person = await _keeper.GetUserAsync(managerId, token, cancellationToken);
        if (!string.IsNullOrWhiteSpace(person?.Email))
        {
            var mail = await _mail.SendMailAsync(new SendMailRequest
            {
                To = [person.Email.Trim()],
                Subject = title,
                Body = $"<p>{System.Net.WebUtility.HtmlEncode(message)}</p><p>Onay kutusu: /apps/grc/risk/onay</p>",
                IsHtml = true,
                DomainName = _requestContext.DomainName
            }, cancellationToken);
            result.MailSent = mail.Success;
            if (!mail.Success)
                _logger.LogWarning("GRC risk acceptance mail failed: {Error}", mail.ErrorMessage);
        }

        return result;
    }

    private async Task<IReadOnlyDictionary<string, object?>?> FindRiskAsync(string riskId, string token, CancellationToken cancellationToken)
    {
        var page = await _dg.QueryPageAsync("grc_riskler", new Dictionary<string, object?>(), "limit=500&expand=false", token, cancellationToken);
        return page.Items.FirstOrDefault(row => string.Equals(WorkItemDataHelper.GetDataId(row), riskId, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> ManagerOfAsync(string? personId, string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(personId))
            return string.Empty;
        var page = await _dg.QueryPageAsync("org_mevkiler", new Dictionary<string, object?>(), "limit=500&expand=false", token, cancellationToken);
        Dictionary<string, object?>? seat = null;
        foreach (var row in page.Items)
        {
            var occupant = WorkItemDataHelper.GetPersonRefId(row, "oturan");
            if (string.Equals(occupant, personId, StringComparison.OrdinalIgnoreCase))
            {
                seat = row as Dictionary<string, object?> ?? new Dictionary<string, object?>(row);
                break;
            }
        }
        if (seat == null)
            return string.Empty;
        var occupantId = WorkItemDataHelper.GetPersonRefId(seat, "oturan");
        if (!string.IsNullOrWhiteSpace(occupantId) && !string.Equals(occupantId, personId, StringComparison.OrdinalIgnoreCase))
            return occupantId;
        var parentId = WorkItemDataHelper.GetPersonRefId(seat, "ust") ?? WorkItemDataHelper.GetString(seat, "ust");
        if (string.IsNullOrWhiteSpace(parentId))
            return string.Empty;
        var parent = page.Items.FirstOrDefault(row => string.Equals(WorkItemDataHelper.GetDataId(row), parentId, StringComparison.OrdinalIgnoreCase));
        return parent == null ? string.Empty : (WorkItemDataHelper.GetPersonRefId(parent, "oturan") ?? string.Empty);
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
