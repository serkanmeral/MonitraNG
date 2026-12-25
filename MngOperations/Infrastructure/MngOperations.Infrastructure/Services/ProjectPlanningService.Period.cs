using System.Text.Json;
using Microsoft.Extensions.Logging;
using MngOperations.Application.Contracts.Planning;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Models;
using MngOperations.Application.Utilities;
using MngOperations.Domain.Constants;

namespace MngOperations.Infrastructure.Services;

public sealed partial class ProjectPlanningService
{
    private const int PeriodMaxSpanDays = 93;
    private const int PeriodMaxEvents = 400;
    private const int PeriodChunk = 80;
    private const int PeriodPageSize = 200;
    private const int PeriodMaxRows = 2000;
    private const int PeriodFolderWalkLimit = 100;
    private const int PeriodResourceLimit = 800;
    private const string DmResourceVersions = "dm_resource_versions";

    public async Task<ProjectPeriodDto> GetProjectPeriodAsync(
        string projectId,
        DateTime? from,
        DateTime? to,
        CancellationToken ct = default)
    {
        var token = RequireToken();
        var window = ResolvePeriodWindow(from, to);
        var project = await LoadProjectOrThrowAsync(projectId, token, ct);
        var wbs = await LoadWbsAsync(projectId, token, ct);
        var faces = await LoadPeriodWorkFacesAsync(wbs, token, ct);
        var wbsById = wbs
            .Where(row => !string.IsNullOrWhiteSpace(row.__dataId))
            .ToDictionary(row => row.__dataId!, StringComparer.Ordinal);

        var events = new List<ProjectPeriodEventDto>();
        var truncated = false;

        if (faces.Count > 0)
        {
            var activity = await LoadPeriodActivitiesAsync(faces, window.From, window.To, token, ct);
            events.AddRange(activity.Events);
            truncated |= activity.Truncated;
        }

        var closedWork = events
            .Where(item => item.Kind == ProjectPeriodKinds.WorkDone && !string.IsNullOrWhiteSpace(item.WorkItemId))
            .Select(item => item.WorkItemId!)
            .ToHashSet(StringComparer.Ordinal);

        var records = await LoadPeriodRecordsAsync(projectId, window.From, window.To, wbsById, faces, closedWork, token, ct);
        events.AddRange(records);

        var files = await LoadPeriodFilesAsync(
            project.diFolderId,
            faces.Keys.ToList(),
            faces,
            window.From,
            window.To,
            token,
            ct);
        events.AddRange(files.Events);
        truncated |= files.Truncated;

        await ResolvePeriodActorsAsync(events, token, ct);

        var ordered = events
            .OrderByDescending(item => item.At)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
        if (ordered.Count > PeriodMaxEvents)
        {
            ordered = ordered.Take(PeriodMaxEvents).ToList();
            truncated = true;
        }

        return new ProjectPeriodDto
        {
            ProjectId = projectId,
            From = window.From,
            To = window.To,
            GeneratedAt = DateTime.UtcNow,
            Truncated = truncated,
            Summary = SummarizePeriod(events),
            Events = ordered
        };
    }

    private static ProjectPeriodSummaryDto SummarizePeriod(IReadOnlyList<ProjectPeriodEventDto> events)
    {
        var summary = new ProjectPeriodSummaryDto();
        foreach (var item in events)
        {
            switch (item.Kind)
            {
                case ProjectPeriodKinds.WorkDone: summary.WorkDone++; break;
                case ProjectPeriodKinds.StatusChange: summary.StatusChange++; break;
                case ProjectPeriodKinds.Comment: summary.Comment++; break;
                case ProjectPeriodKinds.File: summary.File++; break;
                case ProjectPeriodKinds.Meeting: summary.Meeting++; break;
                case ProjectPeriodKinds.Decision: summary.Decision++; break;
                case ProjectPeriodKinds.Gate: summary.Gate++; break;
            }
        }

        return summary;
    }

    private async Task<Dictionary<string, PeriodWorkFace>> LoadPeriodWorkFacesAsync(
        IReadOnlyList<PmWbsRow> wbs,
        string token,
        CancellationToken ct)
    {
        var faces = new Dictionary<string, PeriodWorkFace>(StringComparer.Ordinal);
        foreach (var row in wbs)
        {
            if (string.IsNullOrWhiteSpace(row.workItemId) || faces.ContainsKey(row.workItemId))
                continue;
            faces[row.workItemId] = new PeriodWorkFace
            {
                Id = row.workItemId,
                Title = row.name ?? row.workItemId,
                WbsId = row.__dataId,
                WbsCode = row.wbsCode
            };
        }

        var ids = faces.Keys.ToList();
        for (var index = 0; index < ids.Count; index += PeriodChunk)
        {
            var chunk = ids.Skip(index).Take(PeriodChunk).ToList();
            try
            {
                var page = await _dg.QueryPageAsync(
                    OcDatasets.WorkItems,
                    new Dictionary<string, object?>
                    {
                        ["__dataId"] = new Dictionary<string, object?> { ["$in"] = chunk }
                    },
                    $"limit={chunk.Count}&expand=false",
                    token,
                    ct);
                foreach (var row in page.Items)
                {
                    var id = WorkItemDataHelper.GetDataId(row);
                    if (string.IsNullOrWhiteSpace(id) || !faces.TryGetValue(id, out var face))
                        continue;
                    face.Key = WorkItemDataHelper.GetString(row, "key");
                    var title = WorkItemDataHelper.GetString(row, "title");
                    if (!string.IsNullOrWhiteSpace(title))
                        face.Title = title;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Period work item titles could not be read");
            }
        }

        return faces;
    }

    private async Task<(List<ProjectPeriodEventDto> Events, bool Truncated)> LoadPeriodActivitiesAsync(
        IReadOnlyDictionary<string, PeriodWorkFace> faces,
        DateTime fromUtc,
        DateTime toUtc,
        string token,
        CancellationToken ct)
    {
        var events = new List<ProjectPeriodEventDto>();
        var truncated = false;
        var ids = faces.Keys.ToList();
        var stateIds = new HashSet<string>(StringComparer.Ordinal);
        var activityRows = new List<Dictionary<string, object?>>();
        var commentRows = new List<Dictionary<string, object?>>();

        for (var index = 0; index < ids.Count; index += PeriodChunk)
        {
            var chunk = ids.Skip(index).Take(PeriodChunk).ToList();
            var idMatch = new Dictionary<string, object?> { ["$in"] = chunk };
            var window = new Dictionary<string, object?>
            {
                ["$gte"] = fromUtc,
                ["$lt"] = toUtc
            };

            var activities = await QueryPeriodAsync(
                OcDatasets.Activities,
                new Dictionary<string, object?>
                {
                    ["sourceDataset"] = OcDatasets.WorkItems,
                    ["sourceRecordId"] = idMatch,
                    ["activityDate"] = window
                },
                token,
                ct);
            activityRows.AddRange(activities.Items);
            truncated |= activities.Truncated;

            var comments = await QueryPeriodAsync(
                OcDatasets.Comments,
                new Dictionary<string, object?>
                {
                    ["sourceDataset"] = OcDatasets.WorkItems,
                    ["sourceRecordId"] = new Dictionary<string, object?> { ["$in"] = chunk },
                    ["commentDate"] = new Dictionary<string, object?>
                    {
                        ["$gte"] = fromUtc,
                        ["$lt"] = toUtc
                    }
                },
                token,
                ct);
            commentRows.AddRange(comments.Items);
            truncated |= comments.Truncated;
        }

        foreach (var row in activityRows)
        {
            var fromState = WorkItemDataHelper.GetString(row, "fromStateId");
            var toState = WorkItemDataHelper.GetString(row, "toStateId");
            if (!string.IsNullOrWhiteSpace(fromState)) stateIds.Add(fromState);
            if (!string.IsNullOrWhiteSpace(toState)) stateIds.Add(toState);
        }

        var states = await LoadPeriodStatesAsync(stateIds, token, ct);

        foreach (var row in activityRows)
        {
            var sourceId = WorkItemDataHelper.GetString(row, "sourceRecordId");
            var at = AsPeriodUtc(WorkItemDataHelper.GetDateTime(row, "activityDate"));
            if (string.IsNullOrWhiteSpace(sourceId) || at is null || !faces.TryGetValue(sourceId, out var face))
                continue;
            if (at < fromUtc || at >= toUtc)
                continue;

            var type = WorkItemDataHelper.GetString(row, "activityType");
            var id = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(id))
                continue;

            if (type is "WorkItemCreated" or "WorkItemCreatedFromOrigin")
            {
                events.Add(PeriodEvent(
                    "created:" + id,
                    at.Value,
                    ProjectPeriodKinds.StatusChange,
                    "created",
                    face,
                    WorkItemDataHelper.GetPersonRefId(row, "actor")));
                continue;
            }

            if (!string.Equals(type, "WorkItemTransitioned", StringComparison.Ordinal))
                continue;

            var toStateId = WorkItemDataHelper.GetString(row, "toStateId");
            var fromStateId = WorkItemDataHelper.GetString(row, "fromStateId");
            states.TryGetValue(toStateId ?? "", out var toState);
            states.TryGetValue(fromStateId ?? "", out var fromState);
            var closed = toState?.MarksWorkClosed == true;
            events.Add(PeriodEvent(
                "transition:" + id,
                at.Value,
                closed ? ProjectPeriodKinds.WorkDone : ProjectPeriodKinds.StatusChange,
                closed ? "closed" : "transition",
                face,
                WorkItemDataHelper.GetPersonRefId(row, "actor"),
                StateStep(fromState?.Name ?? fromStateId, toState?.Name ?? toStateId)));
        }

        foreach (var row in commentRows)
        {
            var sourceId = WorkItemDataHelper.GetString(row, "sourceRecordId");
            var at = AsPeriodUtc(WorkItemDataHelper.GetDateTime(row, "commentDate"));
            if (string.IsNullOrWhiteSpace(sourceId) || at is null || !faces.TryGetValue(sourceId, out var face))
                continue;
            if (at < fromUtc || at >= toUtc)
                continue;
            var id = WorkItemDataHelper.GetDataId(row);
            if (string.IsNullOrWhiteSpace(id))
                continue;

            events.Add(PeriodEvent(
                "comment:" + id,
                at.Value,
                ProjectPeriodKinds.Comment,
                null,
                face,
                WorkItemDataHelper.GetPersonRefId(row, "author"),
                Excerpt(WorkItemDataHelper.GetString(row, "body"))));
        }

        return (events, truncated);
    }

    private async Task<List<ProjectPeriodEventDto>> LoadPeriodRecordsAsync(
        string projectId,
        DateTime fromUtc,
        DateTime toUtc,
        IReadOnlyDictionary<string, PmWbsRow> wbsById,
        IReadOnlyDictionary<string, PeriodWorkFace> faces,
        IReadOnlySet<string> closedWork,
        string token,
        CancellationToken ct)
    {
        var decisionsTask = LoadDecisionRowsAsync(projectId, token, ct);
        var meetingsTask = LoadMeetingRowsAsync(projectId, token, ct);
        var actionsTask = LoadMeetingActionRowsAsync(projectId, token, ct);
        var gatesTask = LoadStageGateRowsAsync(projectId, token, ct);
        await Task.WhenAll(decisionsTask, meetingsTask, actionsTask, gatesTask);

        var events = new List<ProjectPeriodEventDto>();

        foreach (var row in await decisionsTask)
        {
            var at = AsPeriodUtc(row.decidedAt);
            if (at is null || at < fromUtc || at >= toUtc)
                continue;
            var wbsId = row.wbsIds?.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
            events.Add(new ProjectPeriodEventDto
            {
                Id = "decision:" + row.__dataId,
                At = at.Value,
                Kind = ProjectPeriodKinds.Decision,
                Note = "decided",
                Title = string.IsNullOrWhiteSpace(row.title) ? (row.__dataId ?? "") : row.title,
                Detail = Excerpt(row.body),
                Actor = EmptyToNull(row.decidedBy),
                WbsId = wbsId,
                WbsCode = WbsCode(wbsById, wbsId),
                WorkItemId = row.workItemIds?.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id)),
                ResourceId = EmptyToNull(row.documentId) ?? row.resourceIds?.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id))
            });
        }

        foreach (var row in await meetingsTask)
        {
            if (string.Equals(PmMeetingStatus.Normalize(row.status), PmMeetingStatus.Cancelled, StringComparison.Ordinal))
                continue;
            var at = AsPeriodUtc(row.startAt ?? row.heldAt ?? row.occurrenceDate);
            if (at is null || at < fromUtc || at >= toUtc)
                continue;
            var held = string.Equals(PmMeetingStatus.Normalize(row.status), PmMeetingStatus.Held, StringComparison.Ordinal);
            events.Add(new ProjectPeriodEventDto
            {
                Id = "meeting:" + row.__dataId,
                At = at.Value,
                Kind = ProjectPeriodKinds.Meeting,
                Note = held ? "held" : "scheduled",
                Title = string.IsNullOrWhiteSpace(row.name) ? (row.__dataId ?? "") : row.name,
                Detail = Excerpt(row.location ?? row.attendees),
                WbsId = EmptyToNull(row.wbsId),
                WbsCode = WbsCode(wbsById, row.wbsId),
                ResourceId = EmptyToNull(row.minutesResourceId)
            });
        }

        foreach (var row in await actionsTask)
        {
            var at = AsPeriodUtc(row.closedAt);
            if (at is null || at < fromUtc || at >= toUtc)
                continue;
            var status = PmMeetingActionStatus.Normalize(row.status);
            if (!PmMeetingActionStatus.IsClosed(status))
                continue;
            if (status == PmMeetingActionStatus.Done
                && !string.IsNullOrWhiteSpace(row.workItemId)
                && closedWork.Contains(row.workItemId))
            {
                continue;
            }

            faces.TryGetValue(row.workItemId ?? "", out var face);
            var done = status == PmMeetingActionStatus.Done;
            events.Add(new ProjectPeriodEventDto
            {
                Id = "action:" + row.__dataId,
                At = at.Value,
                Kind = done ? ProjectPeriodKinds.WorkDone : ProjectPeriodKinds.StatusChange,
                Note = done ? "done" : "waived",
                Title = string.IsNullOrWhiteSpace(row.title) ? (row.__dataId ?? "") : row.title,
                Detail = Excerpt(row.note),
                Actor = EmptyToNull(row.closedBy) ?? EmptyToNull(row.ownerName),
                WbsId = EmptyToNull(row.wbsId) ?? face?.WbsId,
                WbsCode = WbsCode(wbsById, row.wbsId) ?? face?.WbsCode,
                WorkItemId = EmptyToNull(row.workItemId),
                WorkItemKey = face?.Key
            });
        }

        foreach (var row in await gatesTask)
        {
            var status = PmStageGateStatus.Normalize(row.status);
            if (status == PmStageGateStatus.Open)
                continue;
            var at = AsPeriodUtc(row.decidedAt);
            if (at is null || at < fromUtc || at >= toUtc)
                continue;
            events.Add(new ProjectPeriodEventDto
            {
                Id = "gate:" + row.__dataId,
                At = at.Value,
                Kind = ProjectPeriodKinds.Gate,
                Note = status,
                Title = string.IsNullOrWhiteSpace(row.name) ? (row.__dataId ?? "") : row.name,
                Detail = Excerpt(row.note),
                Actor = EmptyToNull(row.decidedBy),
                WbsId = EmptyToNull(row.wbsId),
                WbsCode = WbsCode(wbsById, row.wbsId)
            });
        }

        return events;
    }

    private async Task<(List<ProjectPeriodEventDto> Events, bool Truncated)> LoadPeriodFilesAsync(
        string? folderId,
        IReadOnlyList<string> workItemIds,
        IReadOnlyDictionary<string, PeriodWorkFace> faces,
        DateTime fromUtc,
        DateTime toUtc,
        string token,
        CancellationToken ct)
    {
        var events = new List<ProjectPeriodEventDto>();
        var truncated = false;
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(folderId))
        {
            var library = await CollectPeriodLibraryAsync(folderId, token, ct);
            truncated |= library.Truncated;
            foreach (var pair in library.Names)
                names[pair.Key] = pair.Value;
        }

        var added = new HashSet<string>(StringComparer.Ordinal);
        var resourceIds = names.Keys.ToList();
        for (var index = 0; index < resourceIds.Count; index += PeriodChunk)
        {
            var chunk = resourceIds.Skip(index).Take(PeriodChunk).ToList();
            try
            {
                var page = await QueryPeriodAsync(
                    DmResourceVersions,
                    new Dictionary<string, object?>
                    {
                        ["resourceId"] = new Dictionary<string, object?> { ["$in"] = chunk },
                        ["versionNumber"] = 1,
                        ["createdAt"] = new Dictionary<string, object?>
                        {
                            ["$gte"] = fromUtc,
                            ["$lt"] = toUtc
                        }
                    },
                    token,
                    ct);
                truncated |= page.Truncated;
                foreach (var row in page.Items)
                {
                    if (!IsFirstVersion(row))
                        continue;
                    var resourceId = WorkItemDataHelper.GetString(row, "resourceId");
                    var at = AsPeriodUtc(WorkItemDataHelper.GetDateTime(row, "createdAt"));
                    if (string.IsNullOrWhiteSpace(resourceId) || at is null || at < fromUtc || at >= toUtc)
                        continue;
                    if (!added.Add(resourceId))
                        continue;
                    names.TryGetValue(resourceId, out var name);
                    events.Add(new ProjectPeriodEventDto
                    {
                        Id = "file:" + (WorkItemDataHelper.GetDataId(row) is { Length: > 0 } id ? id : resourceId),
                        At = at.Value,
                        Kind = ProjectPeriodKinds.File,
                        Note = "added",
                        Title = string.IsNullOrWhiteSpace(name) ? resourceId : name,
                        Actor = WorkItemDataHelper.GetString(row, "createdBy"),
                        ResourceId = resourceId
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Period file versions could not be read");
                truncated = true;
            }
        }

        for (var index = 0; index < workItemIds.Count; index += PeriodChunk)
        {
            var chunk = workItemIds.Skip(index).Take(PeriodChunk).ToList();
            try
            {
                var page = await QueryPeriodAsync(
                    DmResourceLinks,
                    new Dictionary<string, object?>
                    {
                        ["targetModule"] = "operationCore",
                        ["targetType"] = "workItem",
                        ["targetId"] = new Dictionary<string, object?> { ["$in"] = chunk },
                        ["createdAt"] = new Dictionary<string, object?>
                        {
                            ["$gte"] = fromUtc,
                            ["$lt"] = toUtc
                        }
                    },
                    token,
                    ct);
                truncated |= page.Truncated;
                foreach (var row in page.Items)
                {
                    var resourceId = WorkItemDataHelper.GetString(row, "resourceId");
                    var at = AsPeriodUtc(WorkItemDataHelper.GetDateTime(row, "createdAt"));
                    if (string.IsNullOrWhiteSpace(resourceId) || at is null || at < fromUtc || at >= toUtc)
                        continue;
                    if (!added.Add(resourceId))
                        continue;
                    var workItemId = WorkItemDataHelper.GetString(row, "targetId");
                    faces.TryGetValue(workItemId ?? "", out var face);
                    names.TryGetValue(resourceId, out var name);
                    events.Add(new ProjectPeriodEventDto
                    {
                        Id = "link:" + (WorkItemDataHelper.GetDataId(row) is { Length: > 0 } id ? id : resourceId),
                        At = at.Value,
                        Kind = ProjectPeriodKinds.File,
                        Note = "bound",
                        Title = string.IsNullOrWhiteSpace(name) ? resourceId : name,
                        Actor = WorkItemDataHelper.GetString(row, "createdBy"),
                        WbsId = face?.WbsId,
                        WbsCode = face?.WbsCode,
                        WorkItemId = workItemId,
                        WorkItemKey = face?.Key,
                        ResourceId = resourceId
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Period document links could not be read");
                truncated = true;
            }
        }

        var missing = events
            .Select(item => item.ResourceId)
            .Where(id => !string.IsNullOrWhiteSpace(id) && !names.ContainsKey(id!))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (missing.Count > 0)
        {
            try
            {
                var page = await _dg.QueryPageAsync(
                    DmResources,
                    new Dictionary<string, object?>
                    {
                        ["__dataId"] = new Dictionary<string, object?> { ["$in"] = missing }
                    },
                    $"limit={Math.Min(missing.Count, 200)}&expand=false",
                    token,
                    ct);
                var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var row in page.Items)
                {
                    var id = WorkItemDataHelper.GetDataId(row);
                    if (string.IsNullOrWhiteSpace(id))
                        continue;
                    if (string.Equals(WorkItemDataHelper.GetString(row, "type"), "folder", StringComparison.OrdinalIgnoreCase))
                        continue;
                    resolved[id] = WorkItemDataHelper.GetString(row, "title")
                        ?? WorkItemDataHelper.GetString(row, "name")
                        ?? id;
                }

                foreach (var item in events)
                {
                    if (item.ResourceId is not null && resolved.TryGetValue(item.ResourceId, out var name))
                        item.Title = name;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Period file names could not be read");
            }
        }

        return (events, truncated);
    }

    private async Task<(Dictionary<string, string> Names, bool Truncated)> CollectPeriodLibraryAsync(
        string folderId,
        string token,
        CancellationToken ct)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var pending = new Queue<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { folderId };
        pending.Enqueue(folderId);
        var walked = 0;
        var truncated = false;

        while (pending.Count > 0 && walked < PeriodFolderWalkLimit && names.Count < PeriodResourceLimit)
        {
            var current = pending.Dequeue();
            walked++;
            DataGatewayPage page;
            try
            {
                page = await _dg.QueryPageAsync(
                    DmResources,
                    new Dictionary<string, object?> { ["parentId"] = current },
                    "limit=200&expand=false",
                    token,
                    ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Period library folder {FolderId} could not be read", current);
                truncated = true;
                continue;
            }

            if (page.Total > page.Items.Count)
                truncated = true;

            foreach (var row in page.Items)
            {
                var id = WorkItemDataHelper.GetDataId(row);
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                var type = WorkItemDataHelper.GetString(row, "type");
                if (string.Equals(type, "folder", StringComparison.OrdinalIgnoreCase))
                {
                    if (seen.Add(id))
                        pending.Enqueue(id);
                    continue;
                }

                names[id] = WorkItemDataHelper.GetString(row, "title")
                    ?? WorkItemDataHelper.GetString(row, "name")
                    ?? id;
                if (names.Count >= PeriodResourceLimit)
                {
                    truncated = true;
                    break;
                }
            }
        }

        if (pending.Count > 0)
            truncated = true;
        return (names, truncated);
    }

    private async Task<Dictionary<string, StateRecord>> LoadPeriodStatesAsync(
        IEnumerable<string> ids,
        string token,
        CancellationToken ct)
    {
        var distinct = ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        var map = new Dictionary<string, StateRecord>(StringComparer.Ordinal);
        if (distinct.Count == 0)
            return map;

        var loaded = await Task.WhenAll(distinct.Select(async id =>
        {
            try
            {
                return (id, state: (StateRecord?)await _metadata.GetStateAsync(id, token, ct));
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Period state {StateId} could not be read", id);
                return (id, state: (StateRecord?)null);
            }
        }));
        foreach (var (id, state) in loaded)
        {
            if (state is not null)
                map[id] = state;
        }

        return map;
    }

    private async Task ResolvePeriodActorsAsync(
        List<ProjectPeriodEventDto> events,
        string token,
        CancellationToken ct)
    {
        var ids = events
            .Select(item => item.ActorId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (ids.Count == 0)
            return;

        try
        {
            var people = await _people.GetPeopleAsync(ids, token, ct);
            foreach (var item in events)
            {
                if (item.ActorId is not null
                    && people.TryGetValue(item.ActorId, out var person)
                    && !string.IsNullOrWhiteSpace(person.Name))
                {
                    item.Actor = person.Name;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Period actor names could not be resolved");
        }
    }

    private async Task<(List<Dictionary<string, object?>> Items, bool Truncated)> QueryPeriodAsync(
        string dataset,
        Dictionary<string, object?> match,
        string token,
        CancellationToken ct)
    {
        var all = new List<Dictionary<string, object?>>();
        var skip = 0;
        while (all.Count < PeriodMaxRows)
        {
            var take = Math.Min(PeriodPageSize, PeriodMaxRows - all.Count);
            var page = await _dg.QueryPageAsync(
                dataset,
                match,
                $"skip={skip}&limit={take}&expand=false",
                token,
                ct);
            all.AddRange(page.Items);
            if (page.Items.Count < take || skip + page.Items.Count >= page.Total)
                return (all, false);
            skip += page.Items.Count;
        }

        return (all, true);
    }

    private static (DateTime From, DateTime To) ResolvePeriodWindow(DateTime? from, DateTime? to)
    {
        if (from is null && to is null)
            return DefaultPeriodWindow();
        if (from is null || to is null)
        {
            throw new OperationCoreException(
                "RANGE_INVALID",
                "Both range ends are required.",
                "Aralığın iki ucu da gerekli.",
                400);
        }

        var fromUtc = AsPeriodUtc(from.Value);
        var toUtc = AsPeriodUtc(to.Value);
        if (toUtc <= fromUtc)
        {
            throw new OperationCoreException(
                "RANGE_INVALID",
                "The range end is not after the start.",
                "Bitiş, başlangıçtan sonra olmalı.",
                400);
        }

        if (toUtc - fromUtc > TimeSpan.FromDays(PeriodMaxSpanDays))
        {
            throw new OperationCoreException(
                "RANGE_TOO_WIDE",
                "The range is longer than 93 days.",
                "Aralık 93 günden uzun olamaz.",
                400);
        }

        return (fromUtc, toUtc);
    }

    private static (DateTime From, DateTime To) DefaultPeriodWindow()
    {
        var zone = TurkeyTime();
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        var endLocal = DateTime.SpecifyKind(localNow.Date.AddDays(1), DateTimeKind.Unspecified);
        var startLocal = DateTime.SpecifyKind(endLocal.AddDays(-7), DateTimeKind.Unspecified);
        return (
            TimeZoneInfo.ConvertTimeToUtc(startLocal, zone),
            TimeZoneInfo.ConvertTimeToUtc(endLocal, zone));
    }

    private static TimeZoneInfo TurkeyTime()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("Turkey", TimeSpan.FromHours(3), "Turkey", "Turkey");
    }

    private static ProjectPeriodEventDto PeriodEvent(
        string id,
        DateTime at,
        string kind,
        string? note,
        PeriodWorkFace face,
        string? actorId,
        string? detail = null) => new()
    {
        Id = id,
        At = at,
        Kind = kind,
        Note = note,
        Title = string.IsNullOrWhiteSpace(face.Title) ? face.Id : face.Title,
        Detail = detail,
        ActorId = EmptyToNull(actorId),
        Actor = EmptyToNull(actorId),
        WbsId = face.WbsId,
        WbsCode = face.WbsCode,
        WorkItemId = face.Id,
        WorkItemKey = face.Key
    };

    private static string? WbsCode(IReadOnlyDictionary<string, PmWbsRow> wbsById, string? wbsId)
    {
        if (string.IsNullOrWhiteSpace(wbsId) || !wbsById.TryGetValue(wbsId, out var row))
            return null;
        return EmptyToNull(row.wbsCode);
    }

    private static string? StateStep(string? from, string? to)
    {
        if (string.IsNullOrWhiteSpace(from) && string.IsNullOrWhiteSpace(to))
            return null;
        return $"{from ?? "—"} → {to ?? "—"}";
    }

    private static string? Excerpt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var flat = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (flat.Contains("  ", StringComparison.Ordinal))
            flat = flat.Replace("  ", " ", StringComparison.Ordinal);
        const int max = 220;
        return flat.Length <= max ? flat : flat[..(max - 1)] + "…";
    }

    private static DateTime AsPeriodUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static DateTime? AsPeriodUtc(DateTime? value) =>
        value is null ? null : AsPeriodUtc(value.Value);

    private static bool IsFirstVersion(IReadOnlyDictionary<string, object?> row)
    {
        if (!row.TryGetValue("versionNumber", out var value) || value is null)
            return false;
        return value switch
        {
            int number => number == 1,
            long number => number == 1,
            double number => Math.Abs(number - 1d) < 0.001,
            JsonElement { ValueKind: JsonValueKind.Number } element => element.TryGetInt32(out var number) && number == 1,
            _ => string.Equals(value.ToString(), "1", StringComparison.Ordinal)
        };
    }

    private sealed class PeriodWorkFace
    {
        public string Id { get; init; } = string.Empty;
        public string? Key { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? WbsId { get; init; }
        public string? WbsCode { get; init; }
    }
}
