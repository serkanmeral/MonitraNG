using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Reports;
using MngOperations.Application.Contracts.Runtime;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Reports;
using MngOperations.Application.Utilities;
using MngOperations.Domain.Constants;

namespace MngOperations.Infrastructure.Services;

/// <summary>
/// Weekly delivery report for a caller-supplied workspace list.
/// The closer is the actor of the transition into the item's current state.
/// </summary>
public sealed class DeliveryReportService : IDeliveryReportService
{
    private const int PageSize = 500;
    private const int MaxRows = 4000;
    private const int ActivityChunk = 80;
    private const int MaxWorkspaces = 40;
    private static readonly TimeSpan MaxSpan = TimeSpan.FromDays(93);
    private static readonly StringComparer Turkish = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);

    private readonly IMngDataGatewayClient _dg;
    private readonly IPersonDirectory _people;
    private readonly IRequestContext _requestContext;
    private readonly ILogger<DeliveryReportService> _logger;

    public DeliveryReportService(
        IMngDataGatewayClient dg,
        IPersonDirectory people,
        IRequestContext requestContext,
        ILogger<DeliveryReportService> logger)
    {
        _dg = dg;
        _people = people;
        _requestContext = requestContext;
        _logger = logger;
    }

    public async Task<DeliveryReportResponse> GetAsync(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> workspaceIds,
        CancellationToken cancellationToken = default)
    {
        RequireReader();
        var token = RequireToken();
        var fromUtc = AsUtc(from);
        var toUtc = AsUtc(to);
        if (toUtc <= fromUtc)
        {
            throw new OperationCoreException(
                "RANGE_INVALID",
                "The report end is not after the start.",
                "Bitiş, başlangıçtan sonra olmalı.",
                400);
        }

        if (toUtc - fromUtc > MaxSpan)
        {
            throw new OperationCoreException(
                "RANGE_TOO_WIDE",
                "The report range is longer than 93 days.",
                "Aralık 93 günden uzun olamaz.",
                400);
        }

        var ids = (workspaceIds ?? Array.Empty<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (ids.Count == 0)
        {
            throw new OperationCoreException(
                "WORKSPACES_REQUIRED",
                "At least one workspace is required.",
                "En az bir çalışma alanı gerekli.",
                400);
        }

        if (ids.Count > MaxWorkspaces)
        {
            throw new OperationCoreException(
                "WORKSPACES_TOO_MANY",
                "Too many workspaces were requested.",
                "En fazla 40 çalışma alanı istenir.",
                400);
        }

        var states = await LoadStatesAsync(token, cancellationToken);
        var names = await LoadWorkspaceNamesAsync(ids, token, cancellationToken);
        var span = toUtc - fromUtc;
        var previousFrom = fromUtc - span;

        var closed = await LoadClosedAsync(ids, fromUtc, toUtc, states, token, cancellationToken);
        var previousClosed = await LoadClosedAsync(ids, previousFrom, fromUtc, states, token, cancellationToken);
        var open = await LoadOpenAsync(ids, token, cancellationToken);
        var activities = await LoadActivitiesAsync(closed.Items.Select(item => item.Id), token, cancellationToken);

        var report = DeliveryReportBuilder.Build(
            fromUtc,
            toUtc,
            ids,
            names,
            closed.Items,
            activities,
            open.Items,
            closed.Truncated || open.Truncated || previousClosed.Truncated);
        var previous = DeliveryReportBuilder.Build(
            previousFrom,
            fromUtc,
            ids,
            names,
            previousClosed.Items,
            Array.Empty<DeliveryActivityHit>(),
            Array.Empty<DeliveryOpenItem>(),
            previousClosed.Truncated);
        report.Summary.PreviousClosedCount = previous.Summary.ClosedCount;
        report.Summary.PreviousPoints = previous.Summary.Points;

        await FillNamesAsync(report, token, cancellationToken);
        return report;
    }

    private async Task FillNamesAsync(DeliveryReportResponse report, string token, CancellationToken cancellationToken)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var person in report.People)
        {
            if (!string.IsNullOrWhiteSpace(person.PersonId))
                ids.Add(person.PersonId);
        }

        foreach (var workspace in report.Workspaces)
        {
            if (!string.IsNullOrWhiteSpace(workspace.TopCloserId))
                ids.Add(workspace.TopCloserId);
        }

        foreach (var item in report.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.AssigneeId))
                ids.Add(item.AssigneeId);
            if (!string.IsNullOrWhiteSpace(item.CloserId))
                ids.Add(item.CloserId);
        }

        var people = ids.Count == 0
            ? new Dictionary<string, PersonDisplayDto>(StringComparer.Ordinal)
            : await _people.GetPeopleAsync(ids, token, cancellationToken);
        var departments = await LoadDepartmentsAsync(ids, token, cancellationToken);

        string NameOf(string? id, string? fallback)
        {
            if (string.IsNullOrWhiteSpace(id))
                return DeliveryReportBuilder.UnknownCloserName;
            if (people.TryGetValue(id, out var person) && !string.IsNullOrWhiteSpace(person.Name))
                return person.Name!;
            return fallback ?? id;
        }

        foreach (var person in report.People)
        {
            if (person.PersonId == null)
                continue;
            person.Name = NameOf(person.PersonId, person.Name);
            if (departments.TryGetValue(person.PersonId, out var department))
                person.Department = department;
        }

        foreach (var workspace in report.Workspaces)
        {
            if (workspace.TopCloserId == null && workspace.ClosedCount == 0)
            {
                workspace.TopCloserName = null;
                continue;
            }

            workspace.TopCloserName = NameOf(workspace.TopCloserId, workspace.TopCloserName);
        }

        foreach (var item in report.Items)
        {
            item.AssigneeName = string.IsNullOrWhiteSpace(item.AssigneeId) ? null : NameOf(item.AssigneeId, item.AssigneeId);
            item.CloserName = NameOf(item.CloserId, item.CloserName);
        }
    }

    private async Task<Dictionary<string, string>> LoadDepartmentsAsync(
        IReadOnlyCollection<string> personIds,
        string token,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (personIds.Count == 0)
            return map;

        try
        {
            var page = await ReadAllAsync(
                "@users",
                new Dictionary<string, object?>
                {
                    ["__dataId"] = new Dictionary<string, object?> { ["$in"] = personIds.ToList() }
                },
                token,
                cancellationToken);
            foreach (var row in page.Items)
            {
                var id = WorkItemDataHelper.GetDataId(row);
                var department = WorkItemDataHelper.GetString(row, "department");
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(department))
                    map[id] = department.Trim();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Delivery report could not read departments");
        }

        return map;
    }

    private async Task<Dictionary<string, StateFace>> LoadStatesAsync(string token, CancellationToken cancellationToken)
    {
        var rows = await _dg.GetAsync<Dictionary<string, object?>>(
            OcDatasets.States,
            "limit=500&expand=false",
            token,
            cancellationToken);
        var map = new Dictionary<string, StateFace>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var id = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(id))
                continue;
            var name = WorkItemDataHelper.GetString(row, "name") ?? "";
            map[id] = new StateFace(name, Turkish.Equals(name.Trim(), "Reddedildi"));
        }

        return map;
    }

    private async Task<Dictionary<string, string>> LoadWorkspaceNamesAsync(
        IReadOnlyList<string> ids,
        string token,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var page = await ReadAllAsync(
                OcDatasets.Workspaces,
                new Dictionary<string, object?>
                {
                    ["__dataId"] = new Dictionary<string, object?> { ["$in"] = ids.ToList() }
                },
                token,
                cancellationToken);
            foreach (var row in page.Items)
            {
                var id = WorkItemDataHelper.GetDataId(row);
                var name = WorkItemDataHelper.GetString(row, "name");
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    map[id] = name.Trim();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Delivery report could not read workspace names");
        }

        return map;
    }

    private async Task<Page<DeliveryClosedItem>> LoadClosedAsync(
        IReadOnlyList<string> workspaceIds,
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyDictionary<string, StateFace> states,
        string token,
        CancellationToken cancellationToken)
    {
        var page = await ReadAllAsync(
            OcDatasets.WorkItems,
            new Dictionary<string, object?>
            {
                ["workspaceId"] = new Dictionary<string, object?> { ["$in"] = workspaceIds.ToList() },
                ["closedAt"] = new Dictionary<string, object?>
                {
                    ["$gte"] = fromUtc,
                    ["$lt"] = toUtc
                }
            },
            token,
            cancellationToken);

        var items = new List<DeliveryClosedItem>();
        foreach (var row in page.Items)
        {
            var closedAt = AsUtc(WorkItemDataHelper.GetDateTime(row, "closedAt"));
            if (closedAt == null || closedAt < fromUtc || closedAt >= toUtc)
                continue;

            var id = WorkItemDataHelper.GetDataId(row);
            var workspaceId = ReadRef(row, "workspaceId");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(workspaceId))
                continue;

            var stateId = ReadRef(row, "stateId");
            states.TryGetValue(stateId ?? "", out var state);
            items.Add(new DeliveryClosedItem(
                id,
                WorkItemDataHelper.GetString(row, "key") ?? "",
                WorkItemDataHelper.GetString(row, "title") ?? "",
                workspaceId,
                stateId,
                state?.Name,
                state?.Rejected == true,
                ReadRef(row, "assignee"),
                closedAt.Value,
                ReadPoints(row)));
        }

        return new Page<DeliveryClosedItem>(items, page.Truncated);
    }

    private async Task<Page<DeliveryOpenItem>> LoadOpenAsync(
        IReadOnlyList<string> workspaceIds,
        string token,
        CancellationToken cancellationToken)
    {
        var page = await ReadAllAsync(
            OcDatasets.WorkItems,
            new Dictionary<string, object?>
            {
                ["workspaceId"] = new Dictionary<string, object?> { ["$in"] = workspaceIds.ToList() },
                ["$or"] = new object[]
                {
                    new Dictionary<string, object?> { ["closedAt"] = null },
                    new Dictionary<string, object?> { ["closedAt"] = new Dictionary<string, object?> { ["$exists"] = false } }
                }
            },
            token,
            cancellationToken);

        var items = new List<DeliveryOpenItem>();
        foreach (var row in page.Items)
        {
            if (WorkItemDataHelper.GetDateTime(row, "closedAt") != null)
                continue;
            var workspaceId = ReadRef(row, "workspaceId");
            if (string.IsNullOrWhiteSpace(workspaceId))
                continue;
            items.Add(new DeliveryOpenItem(workspaceId, ReadPoints(row)));
        }

        return new Page<DeliveryOpenItem>(items, page.Truncated);
    }

    private async Task<List<DeliveryActivityHit>> LoadActivitiesAsync(
        IEnumerable<string> workItemIds,
        string token,
        CancellationToken cancellationToken)
    {
        var ids = workItemIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        var hits = new List<DeliveryActivityHit>();
        for (var index = 0; index < ids.Count; index += ActivityChunk)
        {
            var chunk = ids.Skip(index).Take(ActivityChunk).ToList();
            var page = await ReadAllAsync(
                OcDatasets.Activities,
                new Dictionary<string, object?>
                {
                    ["activityType"] = "WorkItemTransitioned",
                    ["sourceDataset"] = OcDatasets.WorkItems,
                    ["sourceRecordId"] = new Dictionary<string, object?> { ["$in"] = chunk }
                },
                token,
                cancellationToken);
            foreach (var row in page.Items)
            {
                var sourceId = WorkItemDataHelper.GetString(row, "sourceRecordId");
                var at = AsUtc(WorkItemDataHelper.GetDateTime(row, "activityDate"));
                if (string.IsNullOrWhiteSpace(sourceId) || at == null)
                    continue;
                hits.Add(new DeliveryActivityHit(
                    sourceId,
                    WorkItemDataHelper.GetPersonRefId(row, "actor"),
                    ReadToState(row),
                    at.Value));
            }
        }

        return hits;
    }

    private async Task<RawPage> ReadAllAsync(
        string dataset,
        object match,
        string token,
        CancellationToken cancellationToken)
    {
        var all = new List<Dictionary<string, object?>>();
        var skip = 0;
        var truncated = false;
        while (all.Count < MaxRows)
        {
            var take = Math.Min(PageSize, MaxRows - all.Count);
            var page = await _dg.QueryPageAsync(
                dataset,
                match,
                $"skip={skip}&limit={take}&expand=false",
                token,
                cancellationToken);
            all.AddRange(page.Items);
            if (page.Items.Count < take)
                break;
            skip += page.Items.Count;
            if (skip >= page.Total)
                break;
            if (all.Count >= MaxRows && page.Total > all.Count)
            {
                truncated = true;
                break;
            }
        }

        return new RawPage(all, truncated);
    }

    private static string? ReadToState(IReadOnlyDictionary<string, object?> row)
    {
        var direct = WorkItemDataHelper.GetString(row, "toStateId");
        if (!string.IsNullOrWhiteSpace(direct))
            return direct;

        if (!row.TryGetValue("changes", out var changes) || changes is not JsonElement element || element.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var change in element.EnumerateArray())
        {
            if (change.ValueKind != JsonValueKind.Object)
                continue;
            if (!change.TryGetProperty("field", out var field) || field.ValueKind != JsonValueKind.String)
                continue;
            if (!string.Equals(field.GetString(), "stateId", StringComparison.OrdinalIgnoreCase))
                continue;
            if (change.TryGetProperty("to", out var to) && to.ValueKind == JsonValueKind.String)
                return to.GetString();
        }

        return null;
    }

    private static string? ReadRef(IReadOnlyDictionary<string, object?> row, string key) =>
        WorkItemDataHelper.GetPersonRefId(row, key) ?? WorkItemDataHelper.GetString(row, key);

    private static double? ReadPoints(IReadOnlyDictionary<string, object?> row)
    {
        var value = WorkItemDataHelper.GetFieldValue(row, "storyPoints");
        return value switch
        {
            null => null,
            double number => number,
            float number => number,
            decimal number => (double)number,
            int number => number,
            long number => number,
            JsonElement element when element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var parsed) => parsed,
            JsonElement element when element.ValueKind == JsonValueKind.String => ParsePoints(element.GetString()),
            string text => ParsePoints(text),
            _ => ParsePoints(value.ToString())
        };
    }

    private static double? ParsePoints(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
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

    private static DateTime AsUtc(DateTime value) =>
        AsUtc((DateTime?)value)!.Value;

    private void RequireReader()
    {
        if (_requestContext.IsAdmin || _requestContext.IsManager)
            return;

        var groups = _requestContext.UserGroups ?? Array.Empty<string>();
        if (groups.Any(group =>
                string.Equals(group, "Yonetim", StringComparison.OrdinalIgnoreCase)
                || string.Equals(group, "admins", StringComparison.OrdinalIgnoreCase)
                || string.Equals(group, "managers", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        throw new OperationCoreException(
            "FORBIDDEN",
            "The delivery report is limited to management.",
            "Bu raporu Yonetim, yöneticiler ve admins görür.",
            403);
    }

    private string RequireToken()
    {
        if (!string.IsNullOrWhiteSpace(_requestContext.BearerToken))
            return _requestContext.BearerToken!;

        throw new OperationCoreException(
            "UNAUTHORIZED",
            "Bearer token is required.",
            "Oturum gerekli.",
            401);
    }

    private sealed record StateFace(string Name, bool Rejected);

    private sealed record Page<T>(List<T> Items, bool Truncated);

    private sealed record RawPage(List<Dictionary<string, object?>> Items, bool Truncated);
}
