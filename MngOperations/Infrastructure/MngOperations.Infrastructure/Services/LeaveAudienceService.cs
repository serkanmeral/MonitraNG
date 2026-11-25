using System.Text.Json;
using Microsoft.Extensions.Logging;
using MngOperations.Application.Approvals;
using MngOperations.Application.Contracts.Runtime;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Models;
using MngOperations.Application.Utilities;

namespace MngOperations.Infrastructure.Services;

public sealed class LeaveAudienceService : ILeaveAudienceService
{
    private readonly IMngDataGatewayClient _dg;
    private readonly IMetadataCache _metadata;
    private readonly IOrgSeatLookup _seats;
    private readonly IRequestContext _context;
    private readonly ILogger<LeaveAudienceService> _logger;
    private readonly Dictionary<string, LeaveAudienceScope> _cache = new(StringComparer.Ordinal);

    public LeaveAudienceService(
        IMngDataGatewayClient dg,
        IMetadataCache metadata,
        IOrgSeatLookup seats,
        IRequestContext context,
        ILogger<LeaveAudienceService> logger)
    {
        _dg = dg;
        _metadata = metadata;
        _seats = seats;
        _context = context;
        _logger = logger;
    }

    public async Task<LeaveAudienceScope> LoadAsync(WorkspaceRecord workspace, CancellationToken cancellationToken = default)
    {
        if (!LeaveVisibility.Applies(workspace.WorkItemKeyPrefix))
            return LeaveAudienceScope.Open;

        var workspaceId = workspace.DataId ?? string.Empty;
        if (_cache.TryGetValue(workspaceId, out var cached))
            return cached;

        var scope = await BuildAsync(cancellationToken);
        _cache[workspaceId] = scope;
        return scope;
    }

    public async Task EnsureVisibleAsync(
        WorkspaceRecord workspace,
        IReadOnlyDictionary<string, object?> workItem,
        CancellationToken cancellationToken = default)
    {
        var scope = await LoadAsync(workspace, cancellationToken);
        if (!scope.Restricted)
            return;

        var personId = LeaveVisibility.ReadRef(WorkItemDataHelper.GetFieldValue(workItem, LeaveVisibility.PersonField));
        if (LeaveVisibility.CanSee(scope, personId))
            return;

        throw new OperationCoreException(
            "WORK_ITEM_FORBIDDEN",
            "You cannot view this work item.",
            "Bu iş kaydını görüntüleme yetkiniz yok.",
            403);
    }

    public async Task AssignManagerSeatAsync(
        WorkspaceRecord workspace,
        Dictionary<string, object?> workItem,
        string transitionKey,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (!LeaveVisibility.Applies(workspace.WorkItemKeyPrefix))
            return;

        if (!string.Equals(transitionKey, LeaveVisibility.SubmitTransition, StringComparison.OrdinalIgnoreCase))
            return;

        var personId = LeaveVisibility.ReadRef(WorkItemDataHelper.GetFieldValue(workItem, LeaveVisibility.PersonField));
        var seatId = string.IsNullOrWhiteSpace(personId)
            ? null
            : await _seats.ResolveManagerSeatAsync(personId, cancellationToken);

        var catalog = await WorkItemFieldCatalog.BuildEnabledPoolFieldsByKeyAsync(
            workspace, _metadata, token, cancellationToken);
        WorkItemFieldWriter.Apply(
            workItem,
            new Dictionary<string, object?> { [LeaveVisibility.SeatField] = seatId },
            catalog);
    }

    public async Task<List<WorkItemCardDto>> FilterCardsAsync(
        WorkspaceRecord workspace,
        IReadOnlyList<WorkItemCardDto> cards,
        CancellationToken cancellationToken = default)
    {
        var scope = await LoadAsync(workspace, cancellationToken);
        if (!scope.Restricted || cards.Count == 0)
            return cards.ToList();

        return cards.Where(card =>
        {
            var personId = ReadField(card.Fields, LeaveVisibility.PersonField);
            return LeaveVisibility.CanSee(scope, personId);
        }).ToList();
    }

    private async Task<LeaveAudienceScope> BuildAsync(CancellationToken cancellationToken)
    {
        var token = _context.BearerToken ?? string.Empty;
        var settings = await LoadSettingsAsync(token, cancellationToken);
        var ikGroup = ReadText(settings, "ikGrup");
        var fallbackGroup = ReadText(settings, "yoneticiBosGrup");
        var groups = _context.UserGroups ?? Array.Empty<string>();
        var seeAll = InGroup(groups, ikGroup) || InGroup(groups, fallbackGroup);

        IReadOnlySet<string> visible = new HashSet<string>(StringComparer.Ordinal);
        if (!seeAll && !string.IsNullOrWhiteSpace(_context.MngPersonId))
        {
            var seats = await _seats.GetSeatsAsync(cancellationToken);
            visible = OrgSeatApprover.SelfAndSubordinates(seats, _context.MngPersonId)
                .ToHashSet(StringComparer.Ordinal);
        }

        return new LeaveAudienceScope
        {
            Applies = true,
            SeeAll = seeAll,
            PersonId = string.IsNullOrWhiteSpace(_context.MngPersonId) ? null : _context.MngPersonId.Trim(),
            VisiblePersonIds = visible
        };
    }

    private async Task<Dictionary<string, object?>?> LoadSettingsAsync(string? token, CancellationToken cancellationToken)
    {
        try
        {
            var rows = await _dg.GetAsync<Dictionary<string, object?>>(
                LeaveVisibility.SettingsDataset,
                "limit=1&expand=false",
                token,
                cancellationToken);
            return rows.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "İzin ayarı okunamadı. IK ve Yonetim kapalı sayılır.");
            return null;
        }
    }

    private static bool InGroup(IEnumerable<string> groups, string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && groups.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);

    private static string? ReadText(IReadOnlyDictionary<string, object?>? row, string key)
    {
        if (row == null)
            return null;
        var value = WorkItemDataHelper.GetString(row, key);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? ReadField(JsonElement? fields, string key)
    {
        if (fields is not { ValueKind: JsonValueKind.Object } element
            || !element.TryGetProperty(key, out var value))
        {
            return null;
        }

        return LeaveVisibility.ReadRef(value);
    }
}
