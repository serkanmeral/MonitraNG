using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace MngOperations.Infrastructure.Briefing;

public static class WeeklyDeck
{
    private const int Width = 12192000;
    private const int Height = 6858000;
    private const int HeaderH = 760000;
    private const int MarkPxW = 1908;
    private const int MarkPxH = 326;
    private const int FullCircle = 21600000;
    private const string Navy = "0F2744";
    private const string Ink = "2A3547";
    private const string Muted = "5A6A85";
    private const string Blue = "5D87FF";
    private const string Purple = "7C4DFF";
    private const string Green = "13DEB9";
    private const string Amber = "FFAE1F";
    private const string Sky = "49BEFF";
    private const string Coral = "FA896B";
    private const string Slate = "5A6A85";
    private const string Paper = "F4F7FB";
    private const string White = "FFFFFF";
    private const string Line = "E8EDF5";
    private const string Track = "EEF2F8";
    private const string NavySoft = "D6DEE8";

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static byte[] CreateTemplate() => Build(TemplateModel(), template: true);

    public static byte[] Create(WeeklyDeckModel model) => Build(model, template: false);

    public static byte[] CreateManagement(IReadOnlyList<WeeklyOfficeBrief> offices)
    {
        if (offices.Count == 0)
            throw new ArgumentException("A management briefing needs at least one office.", nameof(offices));

        var slides = new List<string>
        {
            ManagementCover(offices[0].Model.WeekLabel),
            OfficeSummary(offices)
        };
        foreach (var office in offices)
        {
            if (!string.IsNullOrWhiteSpace(office.Name))
                office.Model.OfficeName = office.Name;
            slides.AddRange(ContentSlides(office.Model, template: false, celebrations: false));
        }

        slides.Add(Celebrations(CombinedCelebrations(offices), template: false));
        return Pack(slides);
    }

    private static WeeklyDeckModel TemplateModel() => new()
    {
        WeekLabel = "{{weekLabel}}",
        RangeLabel = "{{rangeLabel}}",
        PreviousWeekLabel = "{{previousWeekLabel}}",
        NextWeekLabel = "{{nextWeekLabel}}",
        IntroText = "{{introText}}",
        ClosedText = "{{closedCount}}",
        PointsText = "{{points}}",
        UnpointedText = "{{unpointedCount}}",
        CloserText = "{{closerCount}}",
        RejectedText = "{{rejectedCount}}",
        OpenText = "{{openCount}}",
        ClosedHint = "{{closedDelta}}",
        PointsHint = "{{pointsDelta}}",
        OpenHint = "{{openPoints}}",
        People = [new WeeklyPerson { Key = "p", Name = "{{personName}}", Points = 8, ClosedCount = 2, PreviousPoints = 5 }],
        Areas = [new WeeklyArea { Name = "{{workspaceName}}", Points = 8, PreviousPoints = 5, OpenCount = 3 }],
        Items =
        [
            new WeeklyWorkItem
            {
                Code = "{{itemKey}}",
                Title = "{{itemTitle}}",
                WorkspaceName = "{{workspaceName}}",
                PointsText = "{{points}}",
                CloserKey = "p",
                CloserName = "{{personName}}",
            },
        ],
        Carrying =
        [
            new WeeklyWorkItem
            {
                Code = "{{itemKey}}",
                Title = "{{itemTitle}}",
                WorkspaceName = "{{workspaceName}}",
                StateName = "{{stateName}}",
                PointsText = "{{points}}",
                CloserKey = "p",
                CloserName = "{{personName}}",
            },
        ],
    };

    private static byte[] Build(WeeklyDeckModel model, bool template)
    {
        var slides = new List<string> { Cover(model) };
        slides.AddRange(ContentSlides(model, template));
        return Pack(slides);
    }

    private static List<string> ContentSlides(WeeklyDeckModel model, bool template, bool celebrations = true)
    {
        var slides = new List<string> { Intro(model), Kpis(model) };
        slides.AddRange(PeopleSlides(model, template));
        slides.Add(Areas(model, template));
        slides.AddRange(WorkSlides(model, template));
        if (template || model.Carrying.Count > 0)
            slides.AddRange(CarryingSlides(model, template));
        if (celebrations)
            slides.Add(Celebrations(model, template));
        return slides;
    }

    private static WeeklyDeckModel CombinedCelebrations(IReadOnlyList<WeeklyOfficeBrief> offices)
    {
        var first = offices[0].Model;
        return new WeeklyDeckModel
        {
            OfficeName = "Yönetim",
            WeekLabel = first.WeekLabel,
            NextWeekLabel = first.NextWeekLabel,
            Birthdays = MergeCelebrations(offices.SelectMany(office => office.Model.Birthdays)),
            Anniversaries = MergeCelebrations(offices.SelectMany(office => office.Model.Anniversaries))
        };
    }

    private static List<WeeklyCelebration> MergeCelebrations(IEnumerable<WeeklyCelebration> rows) =>
        rows
            .GroupBy(
                row => $"{row.Name}\u001f{row.When}\u001f{row.Note}",
                StringComparer.CurrentCultureIgnoreCase)
            .Select(group => group.First())
            .OrderBy(row => CelebrationKey(row.When))
            .ThenBy(row => row.Name, StringComparer.Create(Tr, false))
            .ToList();

    private static int CelebrationKey(string? when)
    {
        if (!DateTime.TryParseExact(when, "d MMMM", Tr, DateTimeStyles.None, out var date))
            return 9999;
        var key = date.Month * 100 + date.Day;
        return date.Month == 1 ? key + 1200 : key;
    }

    private static byte[] Pack(IReadOnlyList<string> slides)
    {
        var logo = ReadAsset("abt-logo-white.png");
        var mark = ReadAsset("monitra-logo-white.png");
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "[Content_Types].xml", ContentTypes(slides.Count));
            Write(archive, "_rels/.rels", RootRels);
            Write(archive, "ppt/presentation.xml", Presentation(slides.Count));
            Write(archive, "ppt/_rels/presentation.xml.rels", PresentationRels(slides.Count));
            Write(archive, "ppt/slideLayouts/slideLayout1.xml", SlideLayout);
            Write(archive, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", SlideLayoutRels);
            Write(archive, "ppt/slideMasters/slideMaster1.xml", SlideMaster);
            Write(archive, "ppt/slideMasters/_rels/slideMaster1.xml.rels", SlideMasterRels);
            Write(archive, "ppt/theme/theme1.xml", Theme);
            Write(archive, "ppt/media/abt-logo-white.png", logo);
            Write(archive, "ppt/media/monitra-logo-white.png", mark);
            for (var i = 0; i < slides.Count; i++)
            {
                Write(archive, $"ppt/slides/slide{i + 1}.xml", slides[i]);
                Write(archive, $"ppt/slides/_rels/slide{i + 1}.xml.rels", SlideRels);
            }
        }

        return ms.ToArray();
    }

    private static byte[] ReadAsset(string fileName)
    {
        var beside = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(beside))
            return File.ReadAllBytes(beside);

        var assembly = Assembly.GetExecutingAssembly();
        var resource = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(fileName, StringComparison.Ordinal));
        if (resource == null)
            throw new FileNotFoundException($"Deck asset was not found: {fileName}");
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new FileNotFoundException($"Deck asset was not found: {fileName}");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static string Cover(WeeklyDeckModel model)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        const long logoH = 1100000;
        const long logoW = logoH * 452 / 182;
        shapes.Append(Logo(id.Next(), 640000, 1500000, logoW, logoH));
        shapes.Append(Text(id.Next(), "Haftalık brifing", 640000, 2960000, 10000000, 360000, 1800, false, NavySoft));
        shapes.Append(Text(id.Next(), model.OfficeName, 640000, 3480000, 10800000, 780000, 4400, true, White));
        shapes.Append(Text(id.Next(), model.WeekLabel, 640000, 4400000, 10800000, 420000, 2000, false, NavySoft));
        const long markH = 420000;
        const long markW = markH * MarkPxW / MarkPxH;
        shapes.Append(Logo(id.Next(), 640000, 5980000, markW, markH, "rId3", "MonitraNG"));
        shapes.Append(Text(id.Next(), "Bu sunum MonitraNG tarafından oluşturuldu.", 640000 + markW + 240000, 5980000, 7600000, markH, 1400, false, NavySoft));
        return Slide("Kapak", Navy, shapes.ToString());
    }

    private static string ManagementCover(string weekLabel)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        const long logoH = 1100000;
        const long logoW = logoH * 452 / 182;
        shapes.Append(Logo(id.Next(), 640000, 1500000, logoW, logoH));
        shapes.Append(Text(id.Next(), "Haftalık brifing", 640000, 2960000, 10000000, 360000, 1800, false, NavySoft));
        shapes.Append(Text(id.Next(), "Yönetim", 640000, 3480000, 10800000, 780000, 4400, true, White));
        shapes.Append(Text(id.Next(), weekLabel, 640000, 4400000, 10800000, 420000, 2000, false, NavySoft));
        const long markH = 420000;
        const long markW = markH * MarkPxW / MarkPxH;
        shapes.Append(Logo(id.Next(), 640000, 5980000, markW, markH, "rId3", "MonitraNG"));
        shapes.Append(Text(id.Next(), "Bu sunum MonitraNG tarafından oluşturuldu.", 640000 + markW + 240000, 5980000, 7600000, markH, 1400, false, NavySoft));
        return Slide("Kapak", Navy, shapes.ToString());
    }

    private static string OfficeSummary(IReadOnlyList<WeeklyOfficeBrief> offices)
    {
        var week = offices[0].Model.WeekLabel;
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"Yönetim  ·  {week}"));
        shapes.Append(Text(id.Next(), "Ofisler", 420000, 980000, 8000000, 420000, 2800, true, Ink));
        shapes.Append(Text(id.Next(), "Hazır olan ofis sunumları bu dosyada bölüm olarak durur.", 420000, 1420000, 11000000, 280000, 1400, false, Muted));

        const long tableX = 420000;
        const long tableW = 11350000;
        const long headerY = 1880000;
        shapes.Append(Text(id.Next(), "Ofis", tableX, headerY, 3600000, 280000, 1200, true, Muted));
        shapes.Append(Text(id.Next(), "Kapanan", 4300000, headerY, 1600000, 280000, 1200, true, Muted, "r"));
        shapes.Append(Text(id.Next(), "Puan", 6000000, headerY, 1600000, 280000, 1200, true, Muted, "r"));
        shapes.Append(Text(id.Next(), "Önceki", 7700000, headerY, 1800000, 280000, 1200, true, Muted, "r"));
        shapes.Append(Text(id.Next(), "Süren", 9700000, headerY, 1870000, 280000, 1200, true, Muted, "r"));

        var rowY = 2240000L;
        foreach (var office in offices)
        {
            var model = office.Model;
            var name = string.IsNullOrWhiteSpace(office.Name) ? model.OfficeName : office.Name;
            shapes.Append(Card(id.Next(), tableX, rowY, tableW, 720000));
            shapes.Append(Text(id.Next(), name, tableX + 220000, rowY, 3600000, 720000, 1800, true, Ink));
            shapes.Append(Text(id.Next(), Num(model.ClosedCount), 4300000, rowY, 1600000, 720000, 2000, true, Ink, "r"));
            shapes.Append(Text(id.Next(), Num(model.Points), 6000000, rowY, 1600000, 720000, 2000, true, Ink, "r"));
            shapes.Append(Text(id.Next(), Num(model.PreviousPoints), 7700000, rowY, 1800000, 720000, 2000, true, Ink, "r"));
            shapes.Append(Text(id.Next(), Num(model.Carrying.Count), 9700000, rowY, 1870000, 720000, 2000, true, Ink, "r"));
            rowY += 860000;
        }

        shapes.Append(Text(id.Next(), "Diğer ofisler hazır oldukça bu tabloya satır olarak eklenir.", 420000, 6200000, 11000000, 280000, 1200, false, Muted));
        return Slide("Ofisler", Paper, shapes.ToString());
    }

    private static string Intro(WeeklyDeckModel model)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        shapes.Append(Text(id.Next(), "Bu hafta", 640000, 1280000, 10800000, 480000, 3200, true, Ink));
        shapes.Append(Text(id.Next(), IntroSentence(model), 640000, 1900000, 10800000, 860000, 2400, true, Ink));
        if (!string.IsNullOrWhiteSpace(model.RangeLabel))
            shapes.Append(Text(id.Next(), model.RangeLabel, 640000, 2780000, 10800000, 320000, 1400, false, Muted));
        var rules = new[]
        {
            "Sayı, işi kapatan kişiye yazılır.",
            "Reddedilen iş puana ve kapanan sayıya girmez.",
            "Açık iş bugünkü stoktur. Geçen haftayla kıyaslanmaz.",
        };
        for (var i = 0; i < rules.Length; i++)
        {
            var y = 3600000 + i * 640000L;
            shapes.Append(Oval(id.Next(), 640000, y + 70000, 180000, 180000, Navy));
            shapes.Append(Text(id.Next(), rules[i], 1040000, y, 10000000, 340000, 1800, false, Ink));
        }

        return Slide("Giriş", Paper, shapes.ToString());
    }

    private static string IntroSentence(WeeklyDeckModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.IntroText))
            return model.IntroText;
        var same = Math.Abs(model.Points - model.PreviousPoints) < 0.05;
        var tail = same
            ? "Geçen haftayla aynı."
            : $"Geçen hafta {Num(model.PreviousPoints)} puandı.";
        return $"{Num(model.ClosedCount)} iş kapandı, {Num(model.Points)} puan. {tail}";
    }

    private static string Celebrations(WeeklyDeckModel model, bool template)
    {
        var birthdays = template
            ? new List<WeeklyCelebration> { new() { Name = "{{birthdayName}}", When = "{{birthdayDate}}" } }
            : model.Birthdays;
        var anniversaries = template
            ? new List<WeeklyCelebration> { new() { Name = "{{anniversaryName}}", When = "{{anniversaryDate}}", Note = "{{anniversaryYears}}" } }
            : model.Anniversaries;
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        shapes.Append(Text(id.Next(), "Gelecek hafta", 420000, 860000, 8000000, 360000, 2400, true, Ink));
        var window = string.IsNullOrWhiteSpace(model.NextWeekLabel)
            ? "Doğum günü ve iş yıl dönümü."
            : $"{model.NextWeekLabel}. Doğum günü ve iş yıl dönümü.";
        shapes.Append(Text(id.Next(), window, 420000, 1240000, 11300000, 280000, 1200, false, Muted));
        CelebrationColumn(shapes, id, "Doğum günleri", birthdays, 420000);
        CelebrationColumn(shapes, id, "İş yıl dönümleri", anniversaries, 6320000);
        return Slide("Kutlama", Paper, shapes.ToString());
    }

    private static void CelebrationColumn(StringBuilder shapes, Ids id, string title, IReadOnlyList<WeeklyCelebration> rows, long x)
    {
        const long width = 5450000;
        shapes.Append(Card(id.Next(), x, 1680000, width, 4700000));
        shapes.Append(Text(id.Next(), title, x + 240000, 1820000, width - 480000, 360000, 1800, true, Ink));
        if (rows.Count == 0)
        {
            shapes.Append(Text(id.Next(), "Gelecek hafta yok.", x + 240000, 2500000, width - 480000, 320000, 1400, false, Muted));
            return;
        }

        var rowHeight = Math.Clamp(3600000 / rows.Count, 320000, 520000);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var y = 2360000 + i * rowHeight;
            var meta = string.IsNullOrWhiteSpace(row.Note) ? row.When : $"{row.When}  ·  {row.Note}";
            shapes.Append(Text(id.Next(), row.Name, x + 240000, y, 2800000, rowHeight, 1500, true, Ink));
            shapes.Append(Text(id.Next(), meta, x + 3000000, y, width - 3240000, rowHeight, 1300, false, Muted, "r"));
        }
    }

    private static string Kpis(WeeklyDeckModel model)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        shapes.Append(Text(id.Next(), "Sayılar", 420000, 860000, 6000000, 320000, 2400, true, Ink));
        var basis = string.IsNullOrWhiteSpace(model.PreviousWeekLabel)
            ? "Fark, bir önceki haftaya göredir."
            : $"Fark, bir önceki haftaya göredir: {model.PreviousWeekLabel}.";
        shapes.Append(Text(id.Next(), basis, 420000, 1180000, 11300000, 280000, 1200, false, Muted));
        var cards = new (string Label, string Value, string Hint, string Color)[]
        {
            ("Kapanan iş", model.ClosedText ?? Num(model.ClosedCount), model.ClosedHint ?? Delta(model.ClosedCount, model.PreviousClosedCount, "iş"), Green),
            ("İş puanı", model.PointsText ?? Num(model.Points), model.PointsHint ?? Delta(model.Points, model.PreviousPoints, "puan"), Blue),
            ("Puansız kapanan", model.UnpointedText ?? Num(model.UnpointedCount), "İş sayısına girer. Puan hanesine yazılmaz.", Amber),
            ("Kapatan kişi", model.CloserText ?? Num(model.CloserCount), "Bu aralıkta en az bir iş kapatan.", Sky),
            ("Reddedilen", model.RejectedText ?? Num(model.RejectedCount), "Puana ve kapanan sayıya girmez.", Coral),
            ("Açık iş", model.OpenText ?? Num(model.OpenCount), model.OpenHint ?? $"Bugünkü stok. Açık puan {Num(model.OpenPoints)}. Aralıkla kıyaslanmaz.", Slate),
        };
        for (var i = 0; i < cards.Length; i++)
        {
            var col = i % 3;
            var row = i / 3;
            var x = 420000 + col * 3860000;
            var y = 1620000 + row * 2460000;
            shapes.Append(Kpi(id, cards[i].Label, cards[i].Value, cards[i].Hint, x, y, cards[i].Color));
        }

        return Slide("Bu hafta", Paper, shapes.ToString());
    }

    private static IEnumerable<string> PeopleSlides(WeeklyDeckModel model, bool template)
    {
        var people = template ? model.People : OrderPeople(model.People);
        if (people.Count == 0)
        {
            yield return PeopleSlide(model, people, 0, 1, template);
            yield break;
        }

        const int pageSize = 10;
        var pages = (people.Count + pageSize - 1) / pageSize;
        for (var page = 0; page < pages; page++)
            yield return PeopleSlide(model, people.Skip(page * pageSize).Take(pageSize).ToList(), page, pages, template);
    }

    private static string PeopleSlide(WeeklyDeckModel model, IReadOnlyList<WeeklyPerson> people, int page, int pages, bool template)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        shapes.Append(Text(id.Next(), pages > 1 ? $"Kişiler  ·  {page + 1}/{pages}" : "Kişiler", 420000, 840000, 8000000, 320000, 2400, true, Ink));
        shapes.Append(Text(id.Next(), "Çubuk bu haftanın puanı. Sağdaki sayı bir önceki haftanın puanı ve farktır. Elinde süren işi olan soluklaşmaz.", 420000, 1160000, 11300000, 280000, 1200, false, Muted));
        if (people.Count == 0)
        {
            shapes.Append(Text(id.Next(), "Bu aralıkta kapanan iş yok.", 420000, 2800000, 8000000, 400000, 1600, false, Muted));
            return Slide("Kişiler", Paper, shapes.ToString());
        }

        var max = template ? 10 : Math.Max(1, people.Max(row => row.Points));
        var rowHeight = Math.Clamp(4700000 / people.Count, 360000, 520000);
        for (var i = 0; i < people.Count; i++)
        {
            var row = people[i];
            var quiet = !template && row.Points <= 0 && row.ClosedCount <= 0 && row.InProgressCount <= 0;
            var y = 1560000 + i * rowHeight;
            (string Text, string Color) compare = template
                ? ("{{points}} · önceki {{previousPoints}}", Muted)
                : Compare(row.Points, row.PreviousPoints);
            var nameColor = quiet ? Muted : Ink;
            shapes.Append(Text(id.Next(), row.Name, 420000, y, 3200000, rowHeight / 2, 1400, true, nameColor));
            shapes.Append(Text(id.Next(), PersonLine(row, template), 420000, y + rowHeight / 2, 3200000, rowHeight / 2, 1100, false, Muted));
            var barY = y + rowHeight / 2 - 70000;
            shapes.Append(Rect(id.Next(), 3800000, barY, 4200000, 140000, Track, Track));
            if (!quiet && (template || row.Points > 0))
            {
                var ratio = template ? 0.72 : row.Points / max;
                shapes.Append(Rect(id.Next(), 3800000, barY, (long)(4200000 * Math.Clamp(ratio, 0.02, 1)), 140000, Blue, Blue));
            }

            shapes.Append(Text(id.Next(), compare.Text, 8200000, y, 3600000, rowHeight, 1300, true, compare.Color, "r"));
        }

        return Slide("Kişiler", Paper, shapes.ToString());
    }

    private static string Areas(WeeklyDeckModel model, bool template)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        shapes.Append(Text(id.Next(), "Çalışma alanları", 420000, 840000, 8000000, 320000, 2400, true, Ink));
        shapes.Append(Text(id.Next(), "Sütun bu haftanın puanı. Alt satır bir önceki haftanın puanı. Soluk sütun bu hafta suskun kaldı. Açık sayı bugünkü stoktur.", 420000, 1160000, 11300000, 280000, 1200, false, Muted));
        var areas = template ? model.Areas.ToList() : OrderAreas(model.Areas);
        if (areas.Count == 0)
        {
            shapes.Append(Text(id.Next(), "Bu aralıkta alanı olan kapanış yok.", 420000, 3000000, 8000000, 400000, 1600, false, Muted));
            return Slide("Alanlar", Paper, shapes.ToString());
        }

        var max = template ? 10 : Math.Max(1, areas.Max(row => row.Points));
        var slot = 11300000 / areas.Count;
        var barWidth = Math.Min(460000, (long)(slot * 0.42));
        var baseline = 5000000L;
        var maxHeight = 2600000L;
        for (var i = 0; i < areas.Count; i++)
        {
            var area = areas[i];
            var quiet = !template && area.Points <= 0 && area.ClosedCount <= 0;
            var ratio = template ? 0.7 : quiet ? 0.04 : area.Points / max;
            var barHeight = (long)(maxHeight * Math.Clamp(ratio, 0.04, 1));
            var colX = 480000 + i * slot;
            var x = colX + (slot - barWidth) / 2;
            var color = quiet ? "D5DDE8" : Blue;
            var previousText = template ? "önceki {{previousPoints}}" : $"önceki {Num(area.PreviousPoints)}";
            var diff = template ? ("{{pointsDelta}}", Muted) : DiffLabel(area.Points, area.PreviousPoints);
            shapes.Append(Text(id.Next(), template ? "{{points}}" : Num(area.Points), colX, baseline - barHeight - 280000, slot, 240000, 1200, true, quiet ? Muted : Ink, "ctr"));
            shapes.Append(Rect(id.Next(), x, baseline - barHeight, barWidth, barHeight, color, color));
            shapes.Append(Text(id.Next(), Short(area.Name, 22), colX, baseline + 50000, slot, 240000, 1200, true, quiet ? Muted : Ink, "ctr"));
            shapes.Append(Text(id.Next(), previousText, colX, baseline + 280000, slot, 220000, 1100, false, Muted, "ctr"));
            shapes.Append(Text(id.Next(), diff.Item1, colX, baseline + 480000, slot, 220000, 1200, true, diff.Item2, "ctr"));
            if (area.OpenCount > 0 || template)
                shapes.Append(Text(id.Next(), template ? "açık {{openCount}}" : $"açık {area.OpenCount}", colX, baseline + 700000, slot, 220000, 1100, false, Muted, "ctr"));
        }

        if (!template && model.QuietAreaCount > 0)
            shapes.Append(Text(id.Next(), "İki aralıkta da kapanışı olmayan alanlar bu grafikte yok.", 420000, 6480000, 9000000, 240000, 1100, false, Muted));
        return Slide("Alanlar", Paper, shapes.ToString());
    }

    private static IEnumerable<string> WorkSlides(WeeklyDeckModel model, bool template)
    {
        var blocks = template ? TemplateBlocks(model) : BuildBlocks(model);
        if (blocks.Count == 0)
        {
            yield return WorkSlide(model, [], 0, 1, carrying: false);
            yield break;
        }

        var pages = Paginate(blocks);
        for (var i = 0; i < pages.Count; i++)
            yield return WorkSlide(model, pages[i], i, pages.Count, carrying: false);
    }

    private static IEnumerable<string> CarryingSlides(WeeklyDeckModel model, bool template)
    {
        var blocks = template ? TemplateCarrying(model) : BuildCarrying(model);
        if (blocks.Count == 0)
            yield break;

        var pages = Paginate(blocks);
        for (var i = 0; i < pages.Count; i++)
            yield return WorkSlide(model, pages[i], i, pages.Count, carrying: true);
    }

    private static string WorkSlide(WeeklyDeckModel model, IReadOnlyList<WorkBlock> blocks, int page, int pages, bool carrying)
    {
        var id = new Ids();
        var shapes = new StringBuilder();
        shapes.Append(Header(id, $"{model.OfficeName}  ·  {model.WeekLabel}"));
        var title = carrying ? "Üzerinde çalışılanlar" : "Kapatanların işleri";
        shapes.Append(Text(id.Next(), pages > 1 ? $"{title}  ·  {page + 1}/{pages}" : title, 420000, 840000, 10000000, 320000, 2400, true, Ink));
        var hint = carrying
            ? "Bugünkü sürüyor durumudur. Puan henüz bu haftaya yazılmaz. Atanmamış iş en alttadır."
            : "Her blok, o kişinin bu hafta kapattığı işlerdir. Reddedilen iş listede yoktur.";
        shapes.Append(Text(id.Next(), hint, 420000, 1160000, 11300000, 260000, 1200, false, Muted));
        if (blocks.Count == 0)
        {
            shapes.Append(Text(id.Next(), "Bu aralıkta kapanan iş yok.", 420000, 2800000, 8000000, 400000, 1600, false, Muted));
            return Slide(carrying ? "Süren" : "İşler", Paper, shapes.ToString());
        }

        var y = 1500000L;
        foreach (var block in blocks)
        {
            shapes.Append(DrawBlock(id, block, 420000, y, 11350000));
            y += BlockHeight(block.Items.Count);
        }

        return Slide(carrying ? "Süren" : "İşler", Paper, shapes.ToString());
    }

    private const long WorkHead = 340000;
    private const long WorkRow = 250000;
    private const long WorkGap = 90000;
    private const long WorkCapacity = 5120000;

    private static long BlockHeight(int items) => WorkHead + items * WorkRow + WorkGap;

    private static string DrawBlock(Ids id, WorkBlock block, long x, long y, long width)
    {
        var height = WorkHead + block.Items.Count * WorkRow;
        var shapes = new StringBuilder();
        shapes.Append(Card(id.Next(), x, y, width, height));
        shapes.Append(Rect(id.Next(), x, y, 70000, height, Blue, Blue));
        shapes.Append(Text(id.Next(), block.Name, x + 180000, y + 20000, 6200000, WorkHead - 40000, 1600, true, Ink));
        shapes.Append(Text(id.Next(), block.Meta, x + 6400000, y + 20000, width - 6600000, WorkHead - 40000, 1400, true, Navy, "r"));
        for (var i = 0; i < block.Items.Count; i++)
        {
            var item = block.Items[i];
            var rowY = y + WorkHead + i * WorkRow;
            if (i % 2 == 0)
                shapes.Append(Rect(id.Next(), x + 70000, rowY, width - 70000, WorkRow, "F7F9FC", "F7F9FC"));
            var point = PointLabel(item);
            var showState = !string.IsNullOrWhiteSpace(item.StateName);
            if (showState)
            {
                shapes.Append(Text(id.Next(), item.Code, x + 180000, rowY, 1450000, WorkRow, 1200, true, Blue));
                shapes.Append(Text(id.Next(), Short(item.Title, 32), x + 1650000, rowY, 3900000, WorkRow, 1200, false, Ink));
                shapes.Append(Text(id.Next(), Short(item.WorkspaceName, 16), x + 5600000, rowY, 1900000, WorkRow, 1200, false, Muted));
                shapes.Append(Text(id.Next(), Short(item.StateName, 16), x + 7550000, rowY, 1900000, WorkRow, 1200, false, Ink));
                shapes.Append(Text(id.Next(), point.Text, x + width - 1500000, rowY, 1280000, WorkRow, 1200, true, point.Color, "r"));
            }
            else
            {
                shapes.Append(Text(id.Next(), item.Code, x + 180000, rowY, 1700000, WorkRow, 1200, true, Blue));
                shapes.Append(Text(id.Next(), Short(item.Title, 46), x + 1900000, rowY, 5600000, WorkRow, 1200, false, Ink));
                shapes.Append(Text(id.Next(), Short(item.WorkspaceName, 22), x + 7600000, rowY, 2200000, WorkRow, 1200, false, Muted));
                shapes.Append(Text(id.Next(), point.Text, x + width - 1500000, rowY, 1280000, WorkRow, 1200, true, point.Color, "r"));
            }
        }

        return shapes.ToString();
    }

    private static List<List<WorkBlock>> Paginate(IReadOnlyList<WorkBlock> blocks)
    {
        var pages = new List<List<WorkBlock>>();
        var page = new List<WorkBlock>();
        long used = 0;
        foreach (var block in blocks)
        {
            var index = 0;
            var continued = false;
            while (index < block.Items.Count)
            {
                var room = WorkCapacity - used;
                if (page.Count > 0 && room < WorkHead + WorkRow)
                {
                    pages.Add(page);
                    page = [];
                    used = 0;
                    room = WorkCapacity;
                }

                var fit = (int)Math.Min(block.Items.Count - index, Math.Max(1, (room - WorkHead - WorkGap) / WorkRow));
                if (WorkHead + fit * WorkRow + WorkGap > room && page.Count > 0)
                {
                    pages.Add(page);
                    page = [];
                    used = 0;
                    continue;
                }

                page.Add(new WorkBlock
                {
                    Name = block.Name,
                    Meta = continued ? "devam" : block.Meta,
                    Items = block.Items.Skip(index).Take(fit).ToList(),
                });
                used += BlockHeight(fit);
                index += fit;
                continued = true;
            }
        }

        if (page.Count > 0)
            pages.Add(page);
        return pages;
    }

    private static List<WorkBlock> TemplateBlocks(WeeklyDeckModel model)
    {
        var person = model.People.FirstOrDefault();
        return
        [
            new WorkBlock
            {
                Name = person?.Name ?? "{{personName}}",
                Meta = "{{closedCount}} iş · {{points}} puan",
                Items = model.Items,
            },
        ];
    }

    private static List<WorkBlock> BuildBlocks(WeeklyDeckModel model)
    {
        var people = OrderPeople(model.People).Where(row => row.ClosedCount > 0 || row.Points > 0).ToList();
        var items = model.Items
            .OrderByDescending(row => row.Points ?? -1)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var blocks = new List<WorkBlock>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var person in people)
        {
            var rows = items.Where(row => string.Equals(row.CloserKey, person.Key, StringComparison.OrdinalIgnoreCase)).ToList();
            if (rows.Count == 0)
                continue;
            used.Add(person.Key);
            blocks.Add(new WorkBlock
            {
                Name = person.Name,
                Meta = $"{Num(person.ClosedCount)} iş · {Num(person.Points)} puan",
                Items = rows,
            });
        }

        foreach (var group in items.Where(row => !used.Contains(row.CloserKey)).GroupBy(row => row.CloserKey, StringComparer.OrdinalIgnoreCase))
        {
            var rows = group.ToList();
            blocks.Add(new WorkBlock
            {
                Name = rows[0].CloserName,
                Meta = $"{rows.Count} iş · {Num(rows.Sum(row => row.Points ?? 0))} puan",
                Items = rows,
            });
        }

        return blocks;
    }

    private static List<WorkBlock> TemplateCarrying(WeeklyDeckModel model)
    {
        var person = model.People.FirstOrDefault();
        return
        [
            new WorkBlock
            {
                Name = person?.Name ?? "{{personName}}",
                Meta = "sürüyor {{inProgressCount}}",
                Items = model.Carrying,
            },
        ];
    }

    private static List<WorkBlock> BuildCarrying(WeeklyDeckModel model)
    {
        var items = model.Carrying
            .OrderByDescending(row => row.Points ?? -1)
            .ThenBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var blocks = new List<WorkBlock>();
        foreach (var group in items
            .Where(row => !string.Equals(row.CloserKey, "unassigned", StringComparison.OrdinalIgnoreCase))
            .GroupBy(row => row.CloserKey, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Sum(row => row.Points ?? 0))
            .ThenByDescending(group => group.Count())
            .ThenBy(group => group.First().CloserName, StringComparer.Create(Tr, false)))
        {
            var rows = group.ToList();
            blocks.Add(new WorkBlock
            {
                Name = rows[0].CloserName,
                Meta = $"{rows.Count} iş sürüyor",
                Items = rows,
            });
        }

        var loose = items.Where(row => string.Equals(row.CloserKey, "unassigned", StringComparison.OrdinalIgnoreCase)).ToList();
        if (loose.Count > 0)
        {
            blocks.Add(new WorkBlock
            {
                Name = "Atanmamış",
                Meta = $"{loose.Count} iş sürüyor",
                Items = loose,
            });
        }

        return blocks;
    }

    private static string PersonLine(WeeklyPerson row, bool template)
    {
        if (template)
            return "{{closedCount}} iş · sürüyor {{inProgressCount}}";
        var closed = row.ClosedCount > 0;
        var carrying = row.InProgressCount > 0;
        if (closed && carrying)
            return $"{Num(row.ClosedCount)} iş · sürüyor {row.InProgressCount}";
        if (closed)
            return $"{Num(row.ClosedCount)} iş";
        if (carrying)
            return $"kapanış yok · sürüyor {row.InProgressCount}";
        return "Bu hafta kapanış yok";
    }

    private static List<WeeklyPerson> OrderPeople(IEnumerable<WeeklyPerson> people) =>
        people
            .OrderByDescending(row => row.Points > 0 || row.ClosedCount > 0)
            .ThenByDescending(row => row.InProgressCount > 0)
            .ThenByDescending(row => row.Points)
            .ThenByDescending(row => row.InProgressCount)
            .ThenByDescending(row => row.PreviousPoints)
            .ThenBy(row => row.Name, StringComparer.Create(Tr, false))
            .ToList();

    private static List<WeeklyArea> OrderAreas(IEnumerable<WeeklyArea> areas) =>
        areas
            .Where(row => row.Points > 0 || row.ClosedCount > 0 || row.PreviousPoints > 0 || row.PreviousClosedCount > 0)
            .OrderByDescending(row => row.Points > 0 || row.ClosedCount > 0)
            .ThenByDescending(row => row.Points)
            .ThenByDescending(row => row.PreviousPoints)
            .ThenBy(row => row.Name, StringComparer.Create(Tr, false))
            .ToList();

    private static (string Text, string Color) Compare(double current, double previous)
    {
        var mark = DiffLabel(current, previous);
        return ($"{Num(current)} · önceki {Num(previous)} · {mark.Text}", mark.Color);
    }

    private static (string Text, string Color) DiffLabel(double current, double previous)
    {
        var diff = current - previous;
        if (Math.Abs(diff) < 0.05)
            return ("aynı", Muted);
        var sign = diff > 0 ? "+" : "−";
        return ($"{sign}{Num(Math.Abs(diff))}", diff > 0 ? "0F766E" : "C24141");
    }

    private static (string Text, string Color) PointLabel(WeeklyWorkItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.PointsText))
            return (item.PointsText, Ink);
        if (item.Points is null)
            return ("puansız", "B86E00");
        return (Num(item.Points.Value), Ink);
    }

    private sealed class WorkBlock
    {
        public string Name { get; init; } = "";
        public string Meta { get; init; } = "";
        public List<WeeklyWorkItem> Items { get; init; } = [];
    }

    private static string Header(Ids id, string right)
    {
        const long logoH = 460000;
        const long logoW = logoH * 452 / 182;
        var logoY = (HeaderH - logoH) / 2;
        const long markH = 280000;
        const long markW = markH * MarkPxW / MarkPxH;
        var markX = Width - 280000 - markW;
        var markY = (HeaderH - markH) / 2;
        return Rect(id.Next(), 0, 0, Width, HeaderH, Navy, Navy) +
               Logo(id.Next(), 260000, logoY, logoW, logoH) +
               Text(id.Next(), right, 3600000, 0, markX - 3720000, HeaderH, 1400, true, White, "r") +
               Logo(id.Next(), markX, markY, markW, markH, "rId3", "MonitraNG");
    }

    private static string Logo(int id, long x, long y, long cx, long cy, string rel = "rId2", string name = "Ankara BT") =>
        $"""
        <p:pic>
          <p:nvPicPr>
            <p:cNvPr id="{id}" name="{Esc(name)}"/>
            <p:cNvPicPr><a:picLocks noChangeAspect="1"/></p:cNvPicPr>
            <p:nvPr/>
          </p:nvPicPr>
          <p:blipFill>
            <a:blip r:embed="{rel}"/>
            <a:stretch><a:fillRect/></a:stretch>
          </p:blipFill>
          <p:spPr>
            <a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm>
            <a:prstGeom prst="rect"><a:avLst/></a:prstGeom>
          </p:spPr>
        </p:pic>
        """;

    private static string Donut(Ids id, long x, long y, long size, long yazilimSweep, string first, string second)
    {
        var end = (int)Math.Clamp(yazilimSweep, 1, FullCircle - 2);
        var hole = (long)(size * 0.62);
        var inset = (size - hole) / 2;
        return Pie(id.Next(), x, y, size, 0, end, first) +
               Pie(id.Next(), x, y, size, end, FullCircle - 1, second) +
               Oval(id.Next(), x + inset, y + inset, hole, hole, White);
    }

    private static long Portion(double part, double total)
    {
        if (total <= 0)
            return FullCircle / 2;
        return (long)Math.Round(FullCircle * (part / total));
    }

    private static string Pie(int id, long x, long y, long size, int start, int end, string color) =>
        $"""
        <p:sp>
          <p:nvSpPr><p:cNvPr id="{id}" name="Pie {id}"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>
          <p:spPr>
            <a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{size}" cy="{size}"/></a:xfrm>
            <a:prstGeom prst="pie"><a:avLst><a:gd name="adj1" fmla="val {start}"/><a:gd name="adj2" fmla="val {end}"/></a:avLst></a:prstGeom>
            <a:solidFill><a:srgbClr val="{color}"/></a:solidFill>
            <a:ln><a:noFill/></a:ln>
          </p:spPr>
          <p:txBody><a:bodyPr/><a:lstStyle/><a:p/></p:txBody>
        </p:sp>
        """;

    private static string Kpi(Ids id, string label, string value, string hint, long x, long y, string accent)
    {
        return Card(id.Next(), x, y, 3660000, 2280000) +
               Rect(id.Next(), x, y, 3660000, 64000, accent, accent) +
               Text(id.Next(), label, x + 180000, y + 160000, 2500000, 280000, 1200, false, Muted) +
               Oval(id.Next(), x + 3080000, y + 180000, 340000, 340000, accent) +
               Text(id.Next(), value, x + 180000, y + 560000, 3200000, 620000, 3200, true, Ink) +
               Text(id.Next(), hint, x + 180000, y + 1400000, 3200000, 640000, 1100, false, Muted);
    }

    private static string Chip(int id, string label, long x, long y, long cx, string color) =>
        $"""
        <p:sp>
          <p:nvSpPr><p:cNvPr id="{id}" name="Chip {id}"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>
          <p:spPr>
            <a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{cx}" cy="360000"/></a:xfrm>
            <a:prstGeom prst="roundRect"><a:avLst><a:gd name="adj" fmla="val 50000"/></a:avLst></a:prstGeom>
            <a:solidFill><a:srgbClr val="{color}"/></a:solidFill>
          </p:spPr>
          <p:txBody><a:bodyPr anchor="ctr"/><a:lstStyle/>
            <a:p><a:pPr algn="ctr"/><a:r><a:rPr lang="tr-TR" sz="1200" b="1"><a:solidFill><a:srgbClr val="{White}"/></a:solidFill><a:latin typeface="Calibri"/></a:rPr><a:t>{Esc(label)}</a:t></a:r></a:p>
          </p:txBody>
        </p:sp>
        """;

    private static string Card(int id, long x, long y, long cx, long cy) =>
        Rect(id, x, y, cx, cy, White, Line, 12700, "roundRect");

    private static string Rect(int id, long x, long y, long cx, long cy, string fill, string line, int lineWidth = 0, string geom = "rect") =>
        $"""
        <p:sp>
          <p:nvSpPr><p:cNvPr id="{id}" name="Shape {id}"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr>
          <p:spPr>
            <a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{Math.Max(0, cx)}" cy="{Math.Max(0, cy)}"/></a:xfrm>
            <a:prstGeom prst="{geom}"><a:avLst/></a:prstGeom>
            <a:solidFill><a:srgbClr val="{fill}"/></a:solidFill>
            <a:ln w="{lineWidth}"><a:solidFill><a:srgbClr val="{line}"/></a:solidFill></a:ln>
          </p:spPr>
          <p:txBody><a:bodyPr/><a:lstStyle/><a:p/></p:txBody>
        </p:sp>
        """;

    private static string Oval(int id, long x, long y, long cx, long cy, string fill) =>
        Rect(id, x, y, cx, cy, fill, fill, 0, "ellipse");

    private static string Text(int id, string text, long x, long y, long cx, long cy, int sz, bool bold, string color, string align = "l") =>
        $"""
        <p:sp>
          <p:nvSpPr><p:cNvPr id="{id}" name="Text {id}"/><p:cNvSpPr txBox="1"/><p:nvPr/></p:nvSpPr>
          <p:spPr>
            <a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm>
            <a:prstGeom prst="rect"><a:avLst/></a:prstGeom>
            <a:noFill/>
          </p:spPr>
          <p:txBody>
            <a:bodyPr wrap="square" anchor="ctr"/>
            <a:lstStyle/>
            <a:p><a:pPr algn="{align}"/><a:r><a:rPr lang="tr-TR" sz="{sz}"{(bold ? " b=\"1\"" : "")}><a:solidFill><a:srgbClr val="{color}"/></a:solidFill><a:latin typeface="Calibri"/></a:rPr><a:t>{Esc(text)}</a:t></a:r></a:p>
          </p:txBody>
        </p:sp>
        """;

    private static string Slide(string name, string background, string shapes) =>
        $"""
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <p:sld xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main">
          <p:cSld name="{Esc(name)}">
            <p:bg><p:bgPr><a:solidFill><a:srgbClr val="{background}"/></a:solidFill><a:effectLst/></p:bgPr></p:bg>
            <p:spTree>
              <p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>
              <p:grpSpPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="0" cy="0"/><a:chOff x="0" y="0"/><a:chExt cx="0" cy="0"/></a:xfrm></p:grpSpPr>
              {shapes}
            </p:spTree>
          </p:cSld>
          <p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr>
        </p:sld>
        """;

    private static string Num(double value)
    {
        var rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero);
        if (Math.Abs(rounded - Math.Truncate(rounded)) < 0.05)
            return Math.Truncate(rounded).ToString("0", Tr);
        return rounded.ToString("0.0", Tr);
    }

    private static string Delta(double current, double previous, string unit)
    {
        var diff = current - previous;
        if (Math.Abs(diff) < 0.05)
            return $"Önceki haftayla aynı · {Num(previous)} {unit}";
        var sign = diff > 0 ? "+" : "−";
        return $"{sign}{Num(Math.Abs(diff))} {unit} · önceki hafta {Num(previous)}";
    }

    private static string Short(string? name, int max)
    {
        var text = string.IsNullOrWhiteSpace(name) ? "—" : name.Trim();
        return text.Length <= max ? text : text[..Math.Max(1, max - 1)] + "…";
    }

    private static string Esc(string? value) =>
        string.IsNullOrEmpty(value)
            ? ""
            : value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    private static string ContentTypes(int count)
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Default Extension="png" ContentType="image/png"/>""");
        sb.Append("""<Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/>""");
        for (var i = 1; i <= count; i++)
            sb.Append($"""<Override PartName="/ppt/slides/slide{i}.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slide+xml"/>""");
        sb.Append("""<Override PartName="/ppt/slideLayouts/slideLayout1.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slideLayout+xml"/><Override PartName="/ppt/slideMasters/slideMaster1.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.slideMaster+xml"/><Override PartName="/ppt/theme/theme1.xml" ContentType="application/vnd.openxmlformats-officedocument.theme+xml"/></Types>""");
        return sb.ToString();
    }

    private static string Presentation(int count)
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:presentation xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"><p:sldMasterIdLst><p:sldMasterId id="2147483648" r:id="rId1"/></p:sldMasterIdLst><p:sldIdLst>""");
        for (var i = 0; i < count; i++)
            sb.Append($"""<p:sldId id="{256 + i}" r:id="rId{i + 2}"/>""");
        sb.Append($"""</p:sldIdLst><p:sldSz cx="{Width}" cy="{Height}" type="screen16x9"/><p:notesSz cx="6858000" cy="9144000"/></p:presentation>""");
        return sb.ToString();
    }

    private static string PresentationRels(int count)
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster" Target="slideMasters/slideMaster1.xml"/>""");
        for (var i = 0; i < count; i++)
            sb.Append($"""<Relationship Id="rId{i + 2}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slide" Target="slides/slide{i + 1}.xml"/>""");
        sb.Append($"""<Relationship Id="rId{count + 2}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/theme" Target="theme/theme1.xml"/></Relationships>""");
        return sb.ToString();
    }

    private static void Write(ZipArchive archive, string path, string content) =>
        Write(archive, path, Encoding.UTF8.GetBytes(content));

    private static void Write(ZipArchive archive, string path, byte[] bytes)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        stream.Write(bytes, 0, bytes.Length);
    }

    private const string RootRels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="ppt/presentation.xml"/></Relationships>""";
    private const string SlideRels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout" Target="../slideLayouts/slideLayout1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="../media/abt-logo-white.png"/><Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="../media/monitra-logo-white.png"/></Relationships>""";
    private const string SlideLayout = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:sldLayout xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" type="blank" preserve="1"><p:cSld name="Blank"><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="0" cy="0"/><a:chOff x="0" y="0"/><a:chExt cx="0" cy="0"/></a:xfrm></p:grpSpPr></p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>""";
    private const string SlideLayoutRels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideMaster" Target="../slideMasters/slideMaster1.xml"/></Relationships>""";
    private const string SlideMaster = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><p:sldMaster xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"><p:cSld><p:bg><p:bgRef idx="1001"><a:schemeClr val="bg1"/></p:bgRef></p:bg><p:spTree><p:nvGrpSpPr><p:cNvPr id="1" name=""/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="0" cy="0"/><a:chOff x="0" y="0"/><a:chExt cx="0" cy="0"/></a:xfrm></p:grpSpPr></p:spTree></p:cSld><p:clrMap bg1="lt1" tx1="dk1" bg2="lt2" tx2="dk2" accent1="accent1" accent2="accent2" accent3="accent3" accent4="accent4" accent5="accent5" accent6="accent6" hlink="hlink" folHlink="folHlink"/><p:sldLayoutIdLst><p:sldLayoutId id="2147483649" r:id="rId1"/></p:sldLayoutIdLst></p:sldMaster>""";
    private const string SlideMasterRels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/slideLayout" Target="../slideLayouts/slideLayout1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/theme" Target="../theme/theme1.xml"/></Relationships>""";
    private static string Theme => Encoding.UTF8.GetString(ReadAsset("theme1.xml"));

    private sealed class Ids
    {
        private int _value = 2;
        public int Next() => _value++;
    }
}

public sealed class WeeklyOfficeBrief
{
    public string Name { get; set; } = "";
    public WeeklyDeckModel Model { get; set; } = new();
}

public sealed class WeeklyDeckModel
{
    public string OfficeName { get; set; } = "Teknoloji Ofisi";
    public string WeekLabel { get; set; } = "";
    public string RangeLabel { get; set; } = "";
    public string PreviousWeekLabel { get; set; } = "";
    public string NextWeekLabel { get; set; } = "";
    public string? IntroText { get; set; }
    public int ClosedCount { get; set; }
    public double Points { get; set; }
    public int UnpointedCount { get; set; }
    public int CloserCount { get; set; }
    public int RejectedCount { get; set; }
    public int OpenCount { get; set; }
    public double OpenPoints { get; set; }
    public double PreviousClosedCount { get; set; }
    public double PreviousPoints { get; set; }
    public double YazilimPoints { get; set; }
    public double TasarimPoints { get; set; }
    public double YazilimClosed { get; set; }
    public double TasarimClosed { get; set; }
    public int QuietAreaCount { get; set; }
    public string? ClosedText { get; set; }
    public string? PointsText { get; set; }
    public string? UnpointedText { get; set; }
    public string? CloserText { get; set; }
    public string? RejectedText { get; set; }
    public string? OpenText { get; set; }
    public string? ClosedHint { get; set; }
    public string? PointsHint { get; set; }
    public string? OpenHint { get; set; }
    public string? YazilimText { get; set; }
    public string? TasarimText { get; set; }
    public string? TotalText { get; set; }
    public List<WeeklyPerson> People { get; set; } = [];
    public List<WeeklyArea> Areas { get; set; } = [];
    public List<WeeklyWorkItem> Items { get; set; } = [];
    public List<WeeklyWorkItem> Carrying { get; set; } = [];
    public List<WeeklyCelebration> Birthdays { get; set; } = [];
    public List<WeeklyCelebration> Anniversaries { get; set; } = [];
}

public sealed class WeeklyCelebration
{
    public string Name { get; set; } = "";
    public string When { get; set; } = "";
    public string Note { get; set; } = "";
}

public sealed class WeeklyPerson
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public int ClosedCount { get; set; }
    public double Points { get; set; }
    public int PreviousClosedCount { get; set; }
    public double PreviousPoints { get; set; }
    public int InProgressCount { get; set; }
}

public sealed class WeeklyArea
{
    public string Name { get; set; } = "";
    public int ClosedCount { get; set; }
    public double Points { get; set; }
    public int PreviousClosedCount { get; set; }
    public double PreviousPoints { get; set; }
    public int OpenCount { get; set; }
    public string Team { get; set; } = "yazilim";
}

public sealed class WeeklyWorkItem
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string WorkspaceName { get; set; } = "";
    public string StateName { get; set; } = "";
    public double? Points { get; set; }
    public string? PointsText { get; set; }
    public string CloserKey { get; set; } = "";
    public string CloserName { get; set; } = "";
}
