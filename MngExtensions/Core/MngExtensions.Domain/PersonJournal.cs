namespace MngExtensions.Domain;

public readonly record struct JournalPass(
    string Id,
    string? Direction,
    DateTime OccurredUtc,
    string? LocationKey,
    string? DoorKey,
    string? Sinif,
    string? Greeting,
    bool HasPhoto,
    bool Withdrawn = false);

public sealed record JournalEvent(
    string Id,
    string Time,
    string Direction,
    string DoorKey,
    string LocationKey,
    string Mark,
    string Note,
    bool HasPhoto);

public sealed record JournalDay(
    DateOnly Date,
    bool Absent,
    bool Open,
    string Entry,
    string EntryClass,
    string Exit,
    string ExitClass,
    int BreakCount,
    int BreakMinutes,
    int? WorkMinutes,
    IReadOnlyList<JournalEvent> Events);

/// <summary>
/// One person's accepted passages, newest day first.
/// A silent return written because çıkış closed the break is not its own row.
/// </summary>
public static class PersonJournal
{
    public static IReadOnlyList<JournalDay> Build(
        IEnumerable<JournalPass> passes,
        DateOnly from,
        DateOnly to,
        string? locationKey,
        IReadOnlyDictionary<string, AttendanceClock> clocksByDoor,
        AttendanceClock fallback,
        TimeZoneInfo zone)
    {
        var list = passes.Where(pass => !string.IsNullOrWhiteSpace(pass.Id)).ToArray();
        var counted = list.Where(pass => !pass.Withdrawn).ToArray();
        var summary = PassageTimesheet.Build(
            [("person", "Personel")],
            counted.Select(pass => new TimesheetPass(
                "person",
                "Personel",
                pass.Direction,
                pass.OccurredUtc,
                pass.LocationKey,
                pass.DoorKey,
                pass.Sinif)),
            from,
            to,
            locationKey,
            clocksByDoor,
            fallback,
            zone);

        if (summary.Count == 0)
            return [];

        var days = new List<JournalDay>();
        var source = summary[0].Days;
        for (var index = source.Count - 1; index >= 0; index--)
        {
            var day = source[index];
            days.Add(new JournalDay(
                day.Date,
                day.Absent,
                day.Open,
                day.Entry,
                day.EntryClass,
                day.Exit,
                day.ExitClass,
                day.BreakCount,
                day.BreakMinutes,
                day.WorkMinutes,
                day.Absent ? [] : Visible(list, day.Date, clocksByDoor, fallback, zone)));
        }

        return days;
    }

    private static IReadOnlyList<JournalEvent> Visible(
        IReadOnlyList<JournalPass> passes,
        DateOnly date,
        IReadOnlyDictionary<string, AttendanceClock> clocksByDoor,
        AttendanceClock fallback,
        TimeZoneInfo zone)
    {
        var events = passes
            .Select(pass => (Pass: pass, Local: TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(pass.OccurredUtc, DateTimeKind.Utc), zone)))
            .Where(item => DateOnly.FromDateTime(item.Local) == date)
            .OrderBy(item => item.Pass.OccurredUtc)
            .ToArray();

        var visible = new List<JournalEvent>();
        var closedByExit = false;
        foreach (var item in events)
        {
            if (item.Pass.Withdrawn)
            {
                var withdrawn = (item.Pass.Direction ?? string.Empty).Trim().ToLowerInvariant();
                visible.Add(new JournalEvent(
                    item.Pass.Id,
                    item.Local.ToString("HH:mm"),
                    withdrawn,
                    item.Pass.DoorKey?.Trim() ?? string.Empty,
                    item.Pass.LocationKey?.Trim() ?? string.Empty,
                    string.Empty,
                    PassageRules.WithdrawnNote,
                    item.Pass.HasPhoto));
                continue;
            }

            if (Is(item.Pass.Greeting, PassageRules.BreakClosedByExit) && Is(item.Pass.Direction, "return"))
            {
                closedByExit = true;
                continue;
            }

            var direction = (item.Pass.Direction ?? string.Empty).Trim().ToLowerInvariant();
            var note = closedByExit && direction == "out" ? PassageRules.BreakClosedByExit : string.Empty;
            closedByExit = false;

            var clock = ClockFor(item.Pass.DoorKey, clocksByDoor, fallback);
            var mark = direction switch
            {
                "in" => Mark(item.Pass.Sinif, item.Pass.OccurredUtc, clock.Entry, clock.ToleranceMinutes, zone),
                "out" => Mark(item.Pass.Sinif, item.Pass.OccurredUtc, clock.Exit, clock.ToleranceMinutes, zone),
                _ => string.Empty
            };

            visible.Add(new JournalEvent(
                item.Pass.Id,
                item.Local.ToString("HH:mm"),
                direction,
                item.Pass.DoorKey?.Trim() ?? string.Empty,
                item.Pass.LocationKey?.Trim() ?? string.Empty,
                mark,
                note,
                item.Pass.HasPhoto));
        }

        return visible;
    }

    private static string Mark(string? sinif, DateTime occurredUtc, string expected, int tolerance, TimeZoneInfo zone)
    {
        if (Is(sinif, "erken") || Is(sinif, "zamaninda") || Is(sinif, "gec"))
            return sinif!.Trim().ToLowerInvariant();
        return PassageRules.Classify(occurredUtc, expected, tolerance, zone);
    }

    private static AttendanceClock ClockFor(
        string? doorKey,
        IReadOnlyDictionary<string, AttendanceClock> clocksByDoor,
        AttendanceClock fallback)
    {
        if (!string.IsNullOrWhiteSpace(doorKey) && clocksByDoor.TryGetValue(doorKey, out var clock))
            return clock;
        return fallback;
    }

    private static bool Is(string? value, string expected) =>
        string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);
}
