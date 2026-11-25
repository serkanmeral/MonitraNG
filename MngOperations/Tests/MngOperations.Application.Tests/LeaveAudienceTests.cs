using System.Text.Json;
using MngOperations.Application.Approvals;
using MngOperations.Application.Utilities;
using Xunit;

namespace MngOperations.Application.Tests;

public class LeaveAudienceTests
{
    private static readonly OrgSeatRef[] Seats =
    {
        new("root", null, "boss"),
        new("mid", "root", null, new[] { "clerk" }),
        new("leaf", "mid", "lead", new[] { "staff" })
    };

    [Fact]
    public void Staff_manager_seat_is_own_box()
    {
        Assert.Equal("leaf", OrgSeatApprover.ResolveManagerSeat(Seats, "staff"));
    }

    [Fact]
    public void Occupant_manager_seat_is_parent()
    {
        Assert.Equal("mid", OrgSeatApprover.ResolveManagerSeat(Seats, "lead"));
        Assert.Null(OrgSeatApprover.ResolveManagerSeat(Seats, "boss"));
    }

    [Fact]
    public void Empty_box_walks_to_upper_occupant()
    {
        var seats = OrgSeatApprover.SeatsResolvingTo(Seats, "boss");
        Assert.Contains("root", seats);
        Assert.Contains("mid", seats);
        Assert.DoesNotContain("leaf", seats);
    }

    [Fact]
    public void Manager_sees_self_and_everyone_below()
    {
        var visible = OrgSeatApprover.SelfAndSubordinates(Seats, "boss");
        Assert.Contains("boss", visible);
        Assert.Contains("clerk", visible);
        Assert.Contains("lead", visible);
        Assert.Contains("staff", visible);

        var scope = Scope(visible);
        Assert.True(LeaveVisibility.CanSee(scope, "staff"));
        Assert.True(LeaveVisibility.CanSee(scope, "clerk"));
        Assert.False(LeaveVisibility.CanSee(scope, "outsider"));
    }

    [Fact]
    public void Occupant_sees_own_box_not_the_box_above()
    {
        var visible = OrgSeatApprover.SelfAndSubordinates(Seats, "lead");
        Assert.Contains("lead", visible);
        Assert.Contains("staff", visible);
        Assert.DoesNotContain("clerk", visible);
        Assert.DoesNotContain("boss", visible);
    }

    [Fact]
    public void Staff_sees_only_self()
    {
        var visible = OrgSeatApprover.SelfAndSubordinates(Seats, "clerk");
        Assert.Equal(new[] { "clerk" }, visible.OrderBy(id => id).ToArray());
        Assert.True(LeaveVisibility.CanSee(Scope(visible), "clerk"));
        Assert.False(LeaveVisibility.CanSee(Scope(visible), "staff"));
    }

    [Fact]
    public void See_all_skips_the_person_filter()
    {
        var scope = new LeaveAudienceScope { Applies = true, SeeAll = true };
        Assert.True(LeaveVisibility.CanSee(scope, "anyone"));
        Assert.Null(LeaveVisibility.Match(scope));
    }

    [Fact]
    public void Restricted_list_matches_visible_people()
    {
        var match = LeaveVisibility.Match(Scope(new[] { "boss", "staff" }));
        Assert.NotNull(match);
        Assert.True(match!.ContainsKey("extraFields.izin_personelId"));
    }

    [Fact]
    public void Empty_audience_matches_nothing()
    {
        var match = LeaveVisibility.Match(Scope(Array.Empty<string>()));
        Assert.Equal("__none__", match!["__dataId"]);
    }

    [Fact]
    public void Missing_seat_without_fallback_stays_closed()
    {
        using var doc = JsonDocument.Parse(
            """{"permissions":{"mevkiField":"izin_onayMevki","mevkiFallback":false}}""");
        var choice = StateFlowCatalog.ReadMevkiChoice(doc.RootElement, null);
        Assert.True(choice.Configured);
        Assert.False(choice.UseSeat);
        Assert.False(choice.FallbackToGroups);
    }

    [Fact]
    public void Omitted_fallback_keeps_the_group_path()
    {
        using var doc = JsonDocument.Parse(
            """{"permissions":{"mevkiField":"izin_onayMevki"}}""");
        var choice = StateFlowCatalog.ReadMevkiChoice(doc.RootElement, null);
        Assert.True(choice.Configured);
        Assert.True(choice.FallbackToGroups);
    }

    private static LeaveAudienceScope Scope(IEnumerable<string> people) =>
        new()
        {
            Applies = true,
            PersonId = people.FirstOrDefault(),
            VisiblePersonIds = people.ToHashSet(StringComparer.Ordinal)
        };
}
