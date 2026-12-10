using System.Globalization;
using MngOperations.Application.Contracts.Reports;

namespace MngOperations.Application.Reports;

/// <summary>
/// Rolls closed work into the management delivery report.
/// Credit goes to the person who moved the item into its current closing state.
/// Rejected items stay on the row list and out of the production totals.
/// </summary>
public static class DeliveryReportBuilder
{
    public const string UnknownCloserName = "Kapatan bilinmiyor";

    public static DeliveryReportResponse Build(
        DateTime from,
        DateTime to,
        IReadOnlyList<string> workspaceIds,
        IReadOnlyDictionary<string, string> workspaceNames,
        IReadOnlyList<DeliveryClosedItem> closed,
        IReadOnlyList<DeliveryActivityHit> activities,
        IReadOnlyList<DeliveryOpenItem> open,
        bool truncated)
    {
        var wanted = workspaceIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var allowed = wanted.ToHashSet(StringComparer.Ordinal);
        var hitsByItem = activities
            .Where(hit => !string.IsNullOrWhiteSpace(hit.SourceId))
            .GroupBy(hit => hit.SourceId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<DeliveryActivityHit>)group.ToList(), StringComparer.Ordinal);

        var produced = new List<(DeliveryClosedItem Item, string? CloserId)>();
        var rejectedCount = 0;
        var items = new List<DeliveryItemRow>();

        foreach (var item in closed)
        {
            if (!allowed.Contains(item.WorkspaceId))
                continue;

            var closerId = ResolveCloser(item, hitsByItem);
            items.Add(new DeliveryItemRow
            {
                Id = item.Id,
                Key = item.Key,
                Title = item.Title,
                WorkspaceId = item.WorkspaceId,
                StateName = item.StateName,
                Rejected = item.Rejected,
                Points = item.Points,
                AssigneeId = item.AssigneeId,
                CloserId = closerId,
                CloserName = closerId == null ? UnknownCloserName : closerId,
                ClosedAt = item.ClosedAt
            });

            if (item.Rejected)
            {
                rejectedCount++;
                continue;
            }

            produced.Add((item, closerId));
        }

        var people = produced
            .GroupBy(row => row.CloserId ?? "", StringComparer.Ordinal)
            .Select(group =>
            {
                var personId = string.IsNullOrEmpty(group.Key) ? null : group.Key;
                var pointed = group.Where(row => row.Item.Points.HasValue).ToList();
                return new DeliveryPersonRow
                {
                    PersonId = personId,
                    Name = personId == null ? UnknownCloserName : personId,
                    ClosedCount = group.Count(),
                    Points = pointed.Sum(row => row.Item.Points!.Value),
                    UnpointedCount = group.Count(row => !row.Item.Points.HasValue),
                    WorkspaceCount = group.Select(row => row.Item.WorkspaceId).Distinct(StringComparer.Ordinal).Count()
                };
            })
            .OrderByDescending(row => row.Points)
            .ThenByDescending(row => row.ClosedCount)
            .ThenBy(row => row.Name, Turkish)
            .ToList();

        var openByWorkspace = open
            .Where(row => allowed.Contains(row.WorkspaceId))
            .GroupBy(row => row.WorkspaceId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var producedByWorkspace = produced
            .GroupBy(row => row.Item.WorkspaceId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var workspaces = wanted.Select(id =>
        {
            producedByWorkspace.TryGetValue(id, out var rows);
            rows ??= new List<(DeliveryClosedItem Item, string? CloserId)>();
            openByWorkspace.TryGetValue(id, out var openRows);
            openRows ??= new List<DeliveryOpenItem>();
            var closers = rows.Where(row => !string.IsNullOrEmpty(row.CloserId)).Select(row => row.CloserId!).Distinct(StringComparer.Ordinal).Count();
            var top = rows
                .GroupBy(row => row.CloserId ?? "", StringComparer.Ordinal)
                .Select(group => new
                {
                    Id = string.IsNullOrEmpty(group.Key) ? null : group.Key,
                    Points = group.Where(row => row.Item.Points.HasValue).Sum(row => row.Item.Points!.Value),
                    Count = group.Count()
                })
                .OrderByDescending(row => row.Points)
                .ThenByDescending(row => row.Count)
                .FirstOrDefault();

            return new DeliveryWorkspaceRow
            {
                WorkspaceId = id,
                Name = workspaceNames.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : id,
                ClosedCount = rows.Count,
                Points = rows.Where(row => row.Item.Points.HasValue).Sum(row => row.Item.Points!.Value),
                UnpointedCount = rows.Count(row => !row.Item.Points.HasValue),
                CloserCount = closers,
                TopCloserId = top?.Id,
                TopCloserName = top == null ? null : top.Id == null ? UnknownCloserName : top.Id,
                OpenCount = openRows.Count
            };
        })
        .OrderByDescending(row => row.Points)
        .ThenByDescending(row => row.ClosedCount)
        .ThenBy(row => row.Name, Turkish)
        .ToList();

        var openPointed = open.Where(row => allowed.Contains(row.WorkspaceId) && row.Points.HasValue).ToList();
        var summary = new DeliverySummary
        {
            ClosedCount = produced.Count,
            Points = produced.Where(row => row.Item.Points.HasValue).Sum(row => row.Item.Points!.Value),
            UnpointedCount = produced.Count(row => !row.Item.Points.HasValue),
            CloserCount = produced.Select(row => row.CloserId).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).Count(),
            RejectedCount = rejectedCount,
            OpenCount = open.Count(row => allowed.Contains(row.WorkspaceId)),
            OpenPoints = openPointed.Sum(row => row.Points!.Value),
            OpenUnpointedCount = open.Count(row => allowed.Contains(row.WorkspaceId) && !row.Points.HasValue)
        };

        return new DeliveryReportResponse
        {
            From = from,
            To = to,
            Summary = summary,
            People = people,
            Workspaces = workspaces,
            Items = items.OrderByDescending(row => row.ClosedAt).ThenBy(row => row.Key, StringComparer.OrdinalIgnoreCase).ToList(),
            Truncated = truncated
        };
    }

    private static string? ResolveCloser(
        DeliveryClosedItem item,
        IReadOnlyDictionary<string, IReadOnlyList<DeliveryActivityHit>> hitsByItem)
    {
        if (string.IsNullOrWhiteSpace(item.StateId))
            return null;
        if (!hitsByItem.TryGetValue(item.Id, out var hits))
            return null;

        var matches = hits
            .Where(hit => string.Equals(hit.ToStateId, item.StateId, StringComparison.Ordinal))
            .ToList();
        if (matches.Count == 0)
            return null;

        var limit = item.ClosedAt.AddMinutes(1);
        var chosen = matches
            .Where(hit => hit.At <= limit)
            .OrderByDescending(hit => hit.At)
            .FirstOrDefault()
            ?? matches.OrderByDescending(hit => hit.At).First();

        return string.IsNullOrWhiteSpace(chosen.ActorId) ? null : chosen.ActorId.Trim();
    }

    private static readonly StringComparer Turkish = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);
}
