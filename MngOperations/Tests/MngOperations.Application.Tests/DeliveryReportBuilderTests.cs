using MngOperations.Application.Contracts.Reports;
using MngOperations.Application.Reports;
using Xunit;

namespace MngOperations.Application.Tests;

public class DeliveryReportBuilderTests
{
    private static readonly DateTime From = new(2026, 11, 23, 21, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2026, 11, 27, 14, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Credit_goes_to_the_closer_and_skips_missing_points()
    {
        var closed = new[]
        {
            Item("a", "HEY-1", "ws-hey", "done", "Ada", To.AddHours(-2), 5),
            Item("b", "HEY-2", "ws-hey", "done", "Bora", To.AddHours(-3), null)
        };
        var activities = new[]
        {
            Hit("a", "Cem", "done", To.AddHours(-2)),
            Hit("b", "Cem", "done", To.AddHours(-3))
        };

        var report = Build(closed, activities, open: Array.Empty<DeliveryOpenItem>());

        Assert.Equal(2, report.Summary.ClosedCount);
        Assert.Equal(5, report.Summary.Points);
        Assert.Equal(1, report.Summary.UnpointedCount);
        Assert.Equal(1, report.Summary.CloserCount);
        var person = Assert.Single(report.People);
        Assert.Equal("Cem", person.PersonId);
        Assert.Equal(2, person.ClosedCount);
        Assert.Equal(1, person.WorkspaceCount);
    }

    [Fact]
    public void Rejected_work_stays_out_of_the_totals()
    {
        var closed = new[]
        {
            Item("a", "HEY-1", "ws-hey", "done", "Ada", To.AddHours(-2), 3),
            Item("b", "HEY-2", "ws-hey", "rejected", "Ada", To.AddHours(-1), 8, rejected: true, stateName: "Reddedildi")
        };
        var activities = new[]
        {
            Hit("a", "Ada", "done", To.AddHours(-2)),
            Hit("b", "Ada", "rejected", To.AddHours(-1))
        };

        var report = Build(closed, activities, open: Array.Empty<DeliveryOpenItem>());

        Assert.Equal(1, report.Summary.ClosedCount);
        Assert.Equal(3, report.Summary.Points);
        Assert.Equal(1, report.Summary.RejectedCount);
        Assert.Equal(2, report.Items.Count);
        Assert.Contains(report.Items, item => item.Rejected && item.Key == "HEY-2");
    }

    [Fact]
    public void Missing_actor_is_an_unknown_closer()
    {
        var closed = new[]
        {
            Item("a", "HEY-1", "ws-hey", "done", "Ada", To.AddHours(-2), 2)
        };

        var report = Build(closed, Array.Empty<DeliveryActivityHit>(), Array.Empty<DeliveryOpenItem>());

        var person = Assert.Single(report.People);
        Assert.Null(person.PersonId);
        Assert.Equal(DeliveryReportBuilder.UnknownCloserName, person.Name);
        Assert.Equal(0, report.Summary.CloserCount);
        Assert.Equal(1, report.Summary.ClosedCount);
    }

    [Fact]
    public void Later_close_wins_when_the_item_was_closed_twice()
    {
        var closedAt = To.AddHours(-1);
        var closed = new[]
        {
            Item("a", "HEY-1", "ws-hey", "done", "Bora", closedAt, 1)
        };
        var activities = new[]
        {
            Hit("a", "Ada", "done", closedAt.AddDays(-10)),
            Hit("a", "Cem", "done", closedAt)
        };

        var report = Build(closed, activities, Array.Empty<DeliveryOpenItem>());

        Assert.Equal("Cem", Assert.Single(report.Items).CloserId);
    }

    [Fact]
    public void Workspace_row_keeps_an_empty_area_and_names_the_top_closer()
    {
        var closed = new[]
        {
            Item("a", "HEY-1", "ws-hey", "done", "Ada", To.AddHours(-4), 5),
            Item("b", "HEY-2", "ws-hey", "done", "Cem", To.AddHours(-3), 1),
            Item("c", "CIT-1", "ws-cit", "done", "Ada", To.AddHours(-2), 2)
        };
        var activities = new[]
        {
            Hit("a", "Ada", "done", To.AddHours(-4)),
            Hit("b", "Cem", "done", To.AddHours(-3)),
            Hit("c", "Ada", "done", To.AddHours(-2))
        };
        var open = new[] { new DeliveryOpenItem("ws-hey", 8), new DeliveryOpenItem("ws-cit", null) };

        var report = Build(closed, activities, open);

        var hey = Assert.Single(report.Workspaces, row => row.WorkspaceId == "ws-hey");
        Assert.Equal(2, hey.ClosedCount);
        Assert.Equal(6, hey.Points);
        Assert.Equal("Ada", hey.TopCloserId);
        Assert.Equal(1, hey.OpenCount);
        var empty = Assert.Single(report.Workspaces, row => row.WorkspaceId == "ws-empty");
        Assert.Equal(0, empty.ClosedCount);
        Assert.Equal(2, report.Summary.OpenCount);
        Assert.Equal(8, report.Summary.OpenPoints);
        Assert.Equal(1, report.Summary.OpenUnpointedCount);
    }

    private static DeliveryReportResponse Build(
        IReadOnlyList<DeliveryClosedItem> closed,
        IReadOnlyList<DeliveryActivityHit> activities,
        IReadOnlyList<DeliveryOpenItem> open)
    {
        return DeliveryReportBuilder.Build(
            From,
            To,
            new[] { "ws-hey", "ws-cit", "ws-empty" },
            new Dictionary<string, string>
            {
                ["ws-hey"] = "HEY",
                ["ws-cit"] = "CarbonIT",
                ["ws-empty"] = "Caykur"
            },
            closed,
            activities,
            open,
            truncated: false);
    }

    private static DeliveryClosedItem Item(
        string id,
        string key,
        string workspaceId,
        string stateId,
        string assignee,
        DateTime at,
        double? points,
        string? assigneeId = null,
        bool rejected = false,
        string? stateName = null)
    {
        return new DeliveryClosedItem(
            id,
            key,
            key,
            workspaceId,
            stateId,
            stateName ?? (rejected ? "Reddedildi" : "Tamamlandı"),
            rejected,
            assigneeId ?? assignee,
            at,
            points);
    }

    private static DeliveryActivityHit Hit(string sourceId, string actorId, string toStateId, DateTime at) =>
        new(sourceId, actorId, toStateId, at);
}
