using MngExtensions.Domain;

namespace MngExtensions.Tests;

public class PersonJournalTests
{
    private static readonly TimeZoneInfo Zone = PassageRules.IstanbulClock();
    private static readonly AttendanceClock Clocks = new("09:00", "18:00", 15);

    [Fact]
    public void Exit_that_closes_a_break_keeps_the_note_and_hides_the_silent_return()
    {
        var localExit = new DateTime(2026, 11, 20, 13, 0, 0);
        var exitUtc = TimeZoneInfo.ConvertTimeToUtc(localExit, Zone).AddMilliseconds(1);
        JournalPass[] passes =
        [
            Pass("in", 20, 9, 0, hasPhoto: true),
            Pass("break", 20, 12, 0, hasPhoto: true),
            Pass("return", 20, 13, 0, PassageRules.BreakClosedByExit, hasPhoto: false),
            new("out-1", "out", exitUtc, "merkez", "kapi", "erken", "Güle güle.", true)
        ];

        var days = Build(passes, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20));
        var day = Assert.Single(days);
        Assert.False(day.Absent);
        Assert.False(day.Open);
        Assert.Equal(1, day.BreakCount);
        Assert.Equal(60, day.BreakMinutes);
        Assert.Equal(180, day.WorkMinutes);
        Assert.Equal(["in", "break", "out"], day.Events.Select(item => item.Direction).ToArray());
        Assert.Equal(PassageRules.BreakClosedByExit, Assert.Single(day.Events, item => item.Direction == "out").Note);
        Assert.True(day.Events[0].HasPhoto);
        Assert.Equal(string.Empty, day.Events[1].Note);
    }

    [Fact]
    public void A_real_return_stays_on_its_own_row()
    {
        JournalPass[] passes =
        [
            Pass("in", 20, 9, 0),
            Pass("break", 20, 12, 0),
            Pass("return", 20, 12, 20, PassageRules.ReturnGreeting),
            Pass("out", 20, 18, 10)
        ];

        var day = Assert.Single(Build(passes, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20)));
        Assert.Equal(["in", "break", "return", "out"], day.Events.Select(item => item.Direction).ToArray());
        Assert.Equal(string.Empty, day.Events[2].Note);
        Assert.Equal(20, day.BreakMinutes);
    }

    [Fact]
    public void An_open_break_is_listed_and_does_not_add_minutes()
    {
        JournalPass[] passes =
        [
            Pass("in", 20, 9, 5),
            Pass("break", 20, 15, 0, hasPhoto: true)
        ];

        var day = Assert.Single(Build(passes, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20)));
        Assert.True(day.Open);
        Assert.Equal(0, day.BreakCount);
        Assert.Equal(0, day.BreakMinutes);
        Assert.Null(day.WorkMinutes);
        Assert.Equal(2, day.Events.Count);
        Assert.True(day.Events[1].HasPhoto);
    }

    [Fact]
    public void Another_locations_day_has_no_events()
    {
        var passes = new[] { Pass("in", 20, 9, 0, location: "sube") };
        var day = Assert.Single(Build(passes, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20), "merkez"));
        Assert.True(day.Absent);
        Assert.Empty(day.Events);
    }

    [Fact]
    public void Days_come_newest_first()
    {
        JournalPass[] passes =
        [
            Pass("in", 19, 9, 0),
            Pass("out", 19, 18, 0),
            Pass("in", 20, 9, 0),
            Pass("out", 20, 18, 0)
        ];

        var days = Build(passes, new DateOnly(2026, 11, 19), new DateOnly(2026, 11, 20));
        Assert.Equal(new DateOnly(2026, 11, 20), days[0].Date);
        Assert.Equal(new DateOnly(2026, 11, 19), days[1].Date);
    }

    [Fact]
    public void A_withdrawn_exit_stays_visible_and_leaves_the_day_open()
    {
        JournalPass[] passes =
        [
            Pass("in", 20, 9, 0),
            new("out-1", "out", TimeZoneInfo.ConvertTimeToUtc(new DateTime(2026, 11, 20, 16, 0, 0), Zone), "merkez", "kapi", "erken", "Güle güle.", false, true)
        ];

        var day = Assert.Single(Build(passes, new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 20)));
        Assert.True(day.Open);
        Assert.Equal(string.Empty, day.Exit);
        Assert.Equal(PassageRules.WithdrawnNote, Assert.Single(day.Events, item => item.Direction == "out").Note);
    }

    private static IReadOnlyList<JournalDay> Build(
        IEnumerable<JournalPass> passes,
        DateOnly from,
        DateOnly to,
        string? location = null) =>
        PersonJournal.Build(
            passes,
            from,
            to,
            location,
            new Dictionary<string, AttendanceClock> { ["kapi"] = Clocks },
            Clocks,
            Zone);

    private static JournalPass Pass(
        string direction,
        int day,
        int hour,
        int minute,
        string? greeting = null,
        bool hasPhoto = false,
        string location = "merkez")
    {
        var local = new DateTime(2026, 11, day, hour, minute, 0);
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, Zone);
        return new JournalPass($"{direction}-{day}-{hour}", direction, utc, location, "kapi", null, greeting, hasPhoto);
    }
}
