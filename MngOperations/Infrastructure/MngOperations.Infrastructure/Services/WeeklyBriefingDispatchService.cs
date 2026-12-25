using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MngOperations.Application.Configuration;
using MngOperations.Application.Contracts.Notifications;
using MngOperations.Application.Contracts.Reports;
using MngOperations.Application.Exceptions;
using MngOperations.Application.Interfaces;
using MngOperations.Application.Utilities;
using MngOperations.Domain.Constants;
using MngOperations.Infrastructure.Briefing;

namespace MngOperations.Infrastructure.Services;

public sealed class WeeklyBriefingDispatchService : IWeeklyBriefingDispatchService
{
    private static readonly string[] TechnologyPrefixes =
    [
        "HEY", "CIT", "TDH", "TTE", "CAY", "PWP", "PTTERP", "TAKP", "TYEM", "TTRN", "SUAS", "TEDAS"
    ];

    private static readonly string[] DesignPrefixes = ["TAS"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IDeliveryReportService _reports;
    private readonly IWorkspaceVisibilityService _workspaces;
    private readonly IMngDataGatewayClient _data;
    private readonly IMngNotifiersClient _mail;
    private readonly IRequestContext _requestContext;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MngOperationsSettings _settings;
    private readonly ILogger<WeeklyBriefingDispatchService> _logger;

    public WeeklyBriefingDispatchService(
        IDeliveryReportService reports,
        IWorkspaceVisibilityService workspaces,
        IMngDataGatewayClient data,
        IMngNotifiersClient mail,
        IRequestContext requestContext,
        IHttpClientFactory httpClientFactory,
        IOptions<MngOperationsSettings> settings,
        ILogger<WeeklyBriefingDispatchService> logger)
    {
        _reports = reports;
        _workspaces = workspaces;
        _data = data;
        _mail = mail;
        _requestContext = requestContext;
        _httpClientFactory = httpClientFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<WeeklyBriefingDispatchResult> DispatchAsync(
        bool sendMail,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        var built = await BuildTechnologyBriefAsync(cancellationToken);
        var model = built.Model;
        var pptx = WeeklyDeck.Create(model);
        var deckName = $"Haftalık üretim {built.WeekLabel}";
        var resourceId = await PublishDeckAsync(
            pptx,
            built.WeekLabel,
            built.Token,
            _settings.WeeklyBriefing.ProductionFolderId,
            deckName,
            "Haftalik-Brifing-Teknoloji.pptx",
            "Haftalik uretim sunumu",
            $"HBR-URETIM-{built.Monday:yyyyMMdd}",
            cancellationToken);
        var recipients = await MemberEmailsAsync(built.Token, _settings.WeeklyBriefing.GroupName, cancellationToken);
        var mailed = await SendBriefAsync(
            sendMail,
            recipients,
            $"Teknoloji Ofisi · {built.WeekLabel}",
            MailBody("Haftalık brifing hazır.", model, Link(resourceId)),
            $"{deckName}.pptx",
            pptx,
            "Teknoloji Ofisi grubunda e-posta adresi yok.",
            cancellationToken);

        _logger.LogInformation(
            "Weekly briefing published. Week={Week} Closed={Closed} Points={Points} Carrying={Carrying} Recipients={Recipients} Mailed={Mailed} Resource={Resource}",
            built.WeekLabel,
            model.ClosedCount,
            model.Points,
            model.Carrying.Count,
            recipients.Count,
            mailed,
            resourceId);

        return Result(resourceId, built.WeekLabel, model, Link(resourceId), recipients.Count, mailed);
    }

    public async Task<WeeklyBriefingDispatchResult> DispatchManagementAsync(
        bool sendMail,
        string? onlyTo = null,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        var technology = await BuildTechnologyBriefAsync(cancellationToken);
        var design = await BuildDesignBriefAsync(cancellationToken);
        var offices = new List<WeeklyOfficeBrief>
        {
            new() { Name = technology.Model.OfficeName, Model = technology.Model },
            new() { Name = design.Model.OfficeName, Model = design.Model }
        };
        var built = technology;
        var pptx = WeeklyDeck.CreateManagement(offices);
        var folderId = _settings.WeeklyBriefing.ManagementFolderId;
        if (string.IsNullOrWhiteSpace(folderId))
        {
            throw new OperationCoreException(
                "BRIEFING_FOLDER",
                "Management folder is not configured.",
                "Yönetim klasörü ayarlı değil.",
                500);
        }

        var deckName = $"Yönetim brifingi {built.WeekLabel}";
        var resourceId = await PublishDeckAsync(
            pptx,
            built.WeekLabel,
            built.Token,
            folderId,
            deckName,
            "Haftalik-Brifing-Yonetim.pptx",
            "Yonetim brifingi",
            $"HBR-YONETIM-{built.Monday:yyyyMMdd}",
            cancellationToken);
        var recipients = await ManagementRecipientsAsync(built.Token, onlyTo, cancellationToken);
        var mailed = await SendBriefAsync(
            sendMail,
            recipients,
            $"Yönetim · {built.WeekLabel}",
            MailOfficesBody("Yönetim brifingi hazır.", offices, Link(resourceId)),
            $"{deckName}.pptx",
            pptx,
            "Yönetim grubunda e-posta adresi yok.",
            cancellationToken);

        _logger.LogInformation(
            "Management briefing published. Week={Week} Offices={Offices} Recipients={Recipients} Mailed={Mailed} Resource={Resource}",
            built.WeekLabel,
            offices.Count,
            recipients.Count,
            mailed,
            resourceId);

        return Result(
            resourceId,
            built.WeekLabel,
            offices.Sum(item => item.Model.ClosedCount),
            offices.Sum(item => item.Model.Points),
            offices.Sum(item => item.Model.PreviousPoints),
            offices.Sum(item => item.Model.Carrying.Count),
            Link(resourceId),
            recipients.Count,
            mailed);
    }

    public async Task<WeeklyBriefingDispatchResult> DispatchDesignAsync(
        bool sendMail,
        string? onlyTo = null,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        var built = await BuildDesignBriefAsync(cancellationToken);
        var model = built.Model;
        var pptx = WeeklyDeck.Create(model);
        var folderId = _settings.WeeklyBriefing.DesignFolderId;
        if (string.IsNullOrWhiteSpace(folderId))
        {
            throw new OperationCoreException(
                "BRIEFING_FOLDER",
                "Design folder is not configured.",
                "Tasarım klasörü ayarlı değil.",
                500);
        }

        var deckName = $"Haftalık üretim {built.WeekLabel}";
        var resourceId = await PublishDeckAsync(
            pptx,
            built.WeekLabel,
            built.Token,
            folderId,
            deckName,
            "Haftalik-Brifing-Tasarim.pptx",
            "Tasarim ofisi sunumu",
            $"HBR-TASARIM-{built.Monday:yyyyMMdd}",
            cancellationToken);
        var recipients = await PreviewOrGroupAsync(
            built.Token,
            onlyTo,
            _settings.WeeklyBriefing.DesignGroupName,
            cancellationToken);
        var mailed = await SendBriefAsync(
            sendMail,
            recipients,
            $"Tasarım Ofisi · {built.WeekLabel}",
            MailBody("Haftalık brifing hazır.", model, Link(resourceId)),
            $"Tasarım Ofisi {built.WeekLabel}.pptx",
            pptx,
            "Tasarim grubunda e-posta adresi yok.",
            cancellationToken);

        _logger.LogInformation(
            "Design briefing published. Week={Week} Closed={Closed} Points={Points} Carrying={Carrying} Recipients={Recipients} Mailed={Mailed} Resource={Resource}",
            built.WeekLabel,
            model.ClosedCount,
            model.Points,
            model.Carrying.Count,
            recipients.Count,
            mailed,
            resourceId);

        return Result(resourceId, built.WeekLabel, model, Link(resourceId), recipients.Count, mailed);
    }

    private Task<BuiltBrief> BuildTechnologyBriefAsync(CancellationToken cancellationToken) =>
        BuildOfficeBriefAsync(
            "Teknoloji Ofisi",
            TechnologyPrefixes,
            _settings.WeeklyBriefing.GroupName,
            "Teknoloji çalışma alanları bulunamadı.",
            restrictToGroup: false,
            cancellationToken);

    private Task<BuiltBrief> BuildDesignBriefAsync(CancellationToken cancellationToken) =>
        BuildOfficeBriefAsync(
            "Tasarım Ofisi",
            DesignPrefixes,
            _settings.WeeklyBriefing.DesignGroupName,
            "Tasarım çalışma alanı bulunamadı.",
            restrictToGroup: true,
            cancellationToken);

    private async Task<BuiltBrief> BuildOfficeBriefAsync(
        string officeName,
        IReadOnlyList<string> prefixes,
        string groupName,
        string missingMessage,
        bool restrictToGroup,
        CancellationToken cancellationToken)
    {
        RequireReader();
        var token = RequireToken();
        var zone = Istanbul();
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var nowLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        var monday = nowLocal.Date.AddDays(-(((int)nowLocal.DayOfWeek + 6) % 7));
        var fromUtc = ToUtc(monday, zone);
        var toUtc = ToUtc(DateTime.SpecifyKind(nowLocal.DateTime, DateTimeKind.Unspecified), zone);
        var previousMonday = monday.AddDays(-7);
        var previousFromUtc = ToUtc(previousMonday, zone);
        var previousToUtc = ToUtc(previousMonday.AddDays(4).AddHours(17).AddMinutes(30), zone);
        var nextMonday = monday.AddDays(7);
        var weekLabel = WeekLabel(monday, culture);
        var previousWeekLabel = WeekLabel(previousMonday, culture);
        var nextWeekLabel = SpanLabel(nextMonday, nextMonday.AddDays(6), culture);
        var rangeLabel = $"{monday.ToString("d MMMM HH:mm", culture)} – {nowLocal.ToString("d MMMM HH:mm", culture)}";

        var visible = await _workspaces.ListVisibleAsync(cancellationToken);
        var picked = new List<(string Id, string Name)>();
        foreach (var prefix in prefixes)
        {
            var hit = visible.FirstOrDefault(item =>
                string.Equals(item.WorkItemKeyPrefix, prefix, StringComparison.OrdinalIgnoreCase));
            if (hit == null || string.IsNullOrWhiteSpace(hit.DataId))
            {
                _logger.LogWarning("Weekly briefing workspace prefix was not found: {Prefix}", prefix);
                continue;
            }

            picked.Add((hit.DataId, hit.Name));
        }

        if (picked.Count == 0)
        {
            throw new OperationCoreException(
                "BRIEFING_WORKSPACES",
                "No briefing workspaces were found.",
                missingMessage,
                404);
        }

        var ids = picked.Select(item => item.Id).ToList();
        var current = await _reports.GetAsync(fromUtc, toUtc, ids, cancellationToken);
        var previous = await _reports.GetAsync(previousFromUtc, previousToUtc, ids, cancellationToken);
        IReadOnlySet<string>? members = null;
        if (restrictToGroup)
        {
            members = await GroupMemberIdsAsync(groupName, token, cancellationToken);
            current = KeepMembers(current, members);
            previous = KeepMembers(previous, members);
        }

        var names = picked.ToDictionary(item => item.Id, item => item.Name, StringComparer.Ordinal);
        var model = BuildModel(
            current,
            previous,
            picked,
            names,
            weekLabel,
            rangeLabel,
            previousWeekLabel,
            nextWeekLabel);
        if (members != null)
            await ApplyMemberOpenAsync(model, ids, names, members, token, cancellationToken);
        await AddCarryingAsync(model, ids, names, members, token, cancellationToken);
        await AddCelebrationsAsync(model, nextMonday, zone, culture, groupName, token, cancellationToken);
        model.OfficeName = officeName;
        return new BuiltBrief(model, monday, weekLabel, token);
    }

    private Task<List<string>> ManagementRecipientsAsync(
        string token,
        string? onlyTo,
        CancellationToken cancellationToken) =>
        PreviewOrGroupAsync(token, onlyTo, _settings.WeeklyBriefing.ManagementGroupName, cancellationToken);

    private async Task<List<string>> PreviewOrGroupAsync(
        string token,
        string? onlyTo,
        string groupName,
        CancellationToken cancellationToken)
    {
        var single = (onlyTo ?? "").Trim();
        if (single.Length > 0)
        {
            if (!single.Contains('@') || single.Contains(' ') || single.Contains(','))
            {
                throw new OperationCoreException(
                    "BRIEFING_RECIPIENTS",
                    "Preview address is not a single email.",
                    "Önizleme adresi tek bir e-posta olmalı.",
                    400);
            }

            return [single];
        }

        return await MemberEmailsAsync(token, groupName, cancellationToken);
    }

    private async Task<bool> SendBriefAsync(
        bool sendMail,
        List<string> recipients,
        string subject,
        string body,
        string fileName,
        byte[] pptx,
        string emptyGroupMessage,
        CancellationToken cancellationToken)
    {
        if (!sendMail)
            return false;
        if (recipients.Count == 0)
        {
            throw new OperationCoreException(
                "BRIEFING_RECIPIENTS",
                "The briefing group has no email addresses.",
                emptyGroupMessage,
                409);
        }

        var sent = await _mail.SendMailAsync(new SendMailRequest
        {
            To = recipients,
            Subject = subject,
            Body = body,
            IsHtml = true,
            DomainName = string.IsNullOrWhiteSpace(_requestContext.DomainName)
                ? "abt"
                : _requestContext.DomainName,
            Attachments =
            [
                new MailAttachmentDto
                {
                    FileName = fileName,
                    ContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                    ContentBase64 = Convert.ToBase64String(pptx)
                }
            ]
        }, cancellationToken);

        if (!sent.Success)
        {
            throw new OperationCoreException(
                "BRIEFING_MAIL",
                sent.ErrorMessage ?? "Mail was not accepted.",
                "Sunum yüklendi, posta gönderilemedi.",
                502);
        }

        return true;
    }

    private string Link(string resourceId) =>
        $"{_settings.WeeklyBriefing.UiBaseUrl.TrimEnd('/')}/apps/document-intelligence/r/{resourceId}";

    private static WeeklyBriefingDispatchResult Result(
        string resourceId,
        string weekLabel,
        WeeklyDeckModel model,
        string link,
        int recipientCount,
        bool mailed) =>
        new()
        {
            ResourceId = resourceId,
            WeekLabel = weekLabel,
            Link = link,
            ClosedCount = model.ClosedCount,
            Points = model.Points,
            PreviousPoints = model.PreviousPoints,
            CarryingCount = model.Carrying.Count,
            RecipientCount = recipientCount,
            MailSent = mailed
        };

    private static WeeklyBriefingDispatchResult Result(
        string resourceId,
        string weekLabel,
        int closedCount,
        double points,
        double previousPoints,
        int carryingCount,
        string link,
        int recipientCount,
        bool mailed) =>
        new()
        {
            ResourceId = resourceId,
            WeekLabel = weekLabel,
            Link = link,
            ClosedCount = closedCount,
            Points = points,
            PreviousPoints = previousPoints,
            CarryingCount = carryingCount,
            RecipientCount = recipientCount,
            MailSent = mailed
        };

    private void EnsureEnabled()
    {
        if (_settings.WeeklyBriefing.Enabled)
            return;

        throw new OperationCoreException(
            "BRIEFING_DISABLED",
            "Weekly briefing is disabled.",
            "Haftalık brifing kapalı.",
            409);
    }

    private sealed record BuiltBrief(WeeklyDeckModel Model, DateTime Monday, string WeekLabel, string Token);

    private static WeeklyDeckModel BuildModel(
        DeliveryReportResponse current,
        DeliveryReportResponse previous,
        IReadOnlyList<(string Id, string Name)> picked,
        IReadOnlyDictionary<string, string> names,
        string weekLabel,
        string rangeLabel,
        string previousWeekLabel,
        string nextWeekLabel)
    {
        var people = new Dictionary<string, WeeklyPerson>(StringComparer.Ordinal);
        foreach (var row in current.People)
            people[PersonKey(row.PersonId, row.Name)] = new WeeklyPerson
            {
                Key = PersonKey(row.PersonId, row.Name),
                Name = row.Name,
                ClosedCount = row.ClosedCount,
                Points = row.Points
            };

        foreach (var row in previous.People)
        {
            var key = PersonKey(row.PersonId, row.Name);
            if (!people.TryGetValue(key, out var person))
            {
                person = new WeeklyPerson { Key = key, Name = row.Name };
                people[key] = person;
            }

            person.PreviousClosedCount = row.ClosedCount;
            person.PreviousPoints = row.Points;
        }

        var currentAreas = current.Workspaces.ToDictionary(row => row.WorkspaceId, StringComparer.Ordinal);
        var previousAreas = previous.Workspaces.ToDictionary(row => row.WorkspaceId, StringComparer.Ordinal);
        var areas = new List<WeeklyArea>();
        var quiet = 0;
        foreach (var workspace in picked)
        {
            currentAreas.TryGetValue(workspace.Id, out var now);
            previousAreas.TryGetValue(workspace.Id, out var was);
            var closedNow = now?.ClosedCount ?? 0;
            var pointsNow = now?.Points ?? 0;
            var closedWas = was?.ClosedCount ?? 0;
            var pointsWas = was?.Points ?? 0;
            if (closedNow == 0 && pointsNow == 0 && closedWas == 0 && pointsWas == 0)
            {
                quiet++;
                continue;
            }

            areas.Add(new WeeklyArea
            {
                Name = !string.IsNullOrWhiteSpace(now?.Name) ? now!.Name : workspace.Name,
                ClosedCount = closedNow,
                Points = pointsNow,
                PreviousClosedCount = closedWas,
                PreviousPoints = pointsWas,
                OpenCount = now?.OpenCount ?? 0,
                Team = "yazilim"
            });
        }

        var items = new List<WeeklyWorkItem>();
        foreach (var row in current.Items)
        {
            if (row.Rejected)
                continue;
            items.Add(new WeeklyWorkItem
            {
                Code = row.Key,
                Title = row.Title,
                WorkspaceName = names.TryGetValue(row.WorkspaceId, out var name) ? name : "",
                Points = row.Points,
                CloserKey = PersonKey(row.CloserId, row.CloserName),
                CloserName = string.IsNullOrWhiteSpace(row.CloserName) ? "Kapatan bilinmiyor" : row.CloserName
            });
        }

        return new WeeklyDeckModel
        {
            WeekLabel = weekLabel,
            RangeLabel = rangeLabel,
            PreviousWeekLabel = previousWeekLabel,
            NextWeekLabel = nextWeekLabel,
            ClosedCount = current.Summary.ClosedCount,
            Points = current.Summary.Points,
            UnpointedCount = current.Summary.UnpointedCount,
            CloserCount = current.Summary.CloserCount,
            RejectedCount = current.Summary.RejectedCount,
            OpenCount = current.Summary.OpenCount,
            OpenPoints = current.Summary.OpenPoints,
            PreviousClosedCount = previous.Summary.ClosedCount,
            PreviousPoints = previous.Summary.Points,
            QuietAreaCount = quiet,
            People = people.Values.ToList(),
            Areas = areas,
            Items = items
        };
    }

    private async Task AddCarryingAsync(
        WeeklyDeckModel model,
        IReadOnlyList<string> workspaceIds,
        IReadOnlyDictionary<string, string> names,
        IReadOnlySet<string>? members,
        string token,
        CancellationToken cancellationToken)
    {
        var states = await ReadAllAsync(
            OcDatasets.States,
            new Dictionary<string, object?> { ["category"] = "in_progress" },
            token,
            cancellationToken);
        var stateNames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var state in states)
        {
            var id = WorkItemDataHelper.GetDataId(state);
            var name = WorkItemDataHelper.GetString(state, "name");
            if (!string.IsNullOrWhiteSpace(id))
                stateNames[id] = name ?? "";
        }

        if (stateNames.Count == 0)
            return;

        var rows = await ReadAllAsync(
            OcDatasets.WorkItems,
            new Dictionary<string, object?>
            {
                ["workspaceId"] = new Dictionary<string, object?> { ["$in"] = workspaceIds.ToList() },
                ["stateId"] = new Dictionary<string, object?> { ["$in"] = stateNames.Keys.ToList() },
                ["$or"] = new object[]
                {
                    new Dictionary<string, object?> { ["closedAt"] = null },
                    new Dictionary<string, object?> { ["closedAt"] = new Dictionary<string, object?> { ["$exists"] = false } }
                }
            },
            token,
            cancellationToken);

        var assigneeIds = rows
            .Where(row => !IsClosed(row))
            .Select(row => WorkItemDataHelper.GetPersonRefId(row, "assignee"))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var alias = new Dictionary<string, string>(StringComparer.Ordinal);
        var display = new Dictionary<string, string>(StringComparer.Ordinal);
        if (assigneeIds.Count > 0)
        {
            var users = await KeeperPostAsync("User/by-ids", new { ids = assigneeIds }, token, cancellationToken);
            foreach (var user in ReadArray(users, "users"))
            {
                var canonical = ReadString(user, "userId");
                if (string.IsNullOrWhiteSpace(canonical))
                    continue;
                alias[canonical] = canonical;
                var sub = ReadString(user, "keycloakUserId");
                if (!string.IsNullOrWhiteSpace(sub))
                    alias[sub] = canonical;
                display[canonical] = $"{ReadString(user, "firstName")} {ReadString(user, "lastName")}".Trim();
            }
        }

        var carryCount = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (IsClosed(row))
                continue;
            var stateId = WorkItemDataHelper.GetString(row, "stateId");
            if (string.IsNullOrWhiteSpace(stateId) || !stateNames.ContainsKey(stateId))
                stateId = WorkItemDataHelper.GetPersonRefId(row, "stateId");
            if (string.IsNullOrWhiteSpace(stateId) || !stateNames.TryGetValue(stateId, out var stateName))
                continue;

            var workspaceId = WorkItemDataHelper.GetString(row, "workspaceId");
            if (string.IsNullOrWhiteSpace(workspaceId) || !names.ContainsKey(workspaceId))
                workspaceId = WorkItemDataHelper.GetPersonRefId(row, "workspaceId") ?? workspaceId ?? "";
            var assignee = WorkItemDataHelper.GetPersonRefId(row, "assignee");
            var key = string.IsNullOrWhiteSpace(assignee)
                ? "unassigned"
                : alias.TryGetValue(assignee, out var canonical) ? canonical : assignee;
            if (members != null && (key == "unassigned" || !members.Contains(key)))
                continue;
            var who = key == "unassigned"
                ? "Atanmamış"
                : display.TryGetValue(key, out var shown) && !string.IsNullOrWhiteSpace(shown)
                    ? shown
                    : "Atanan bilinmiyor";

            model.Carrying.Add(new WeeklyWorkItem
            {
                Code = WorkItemDataHelper.GetString(row, "key") ?? "",
                Title = WorkItemDataHelper.GetString(row, "title") ?? "",
                WorkspaceName = names.TryGetValue(workspaceId, out var workspaceName) ? workspaceName : "",
                StateName = stateName,
                Points = ReadPoints(row),
                CloserKey = key,
                CloserName = who
            });
            if (key == "unassigned")
                continue;
            carryCount[key] = carryCount.TryGetValue(key, out var count) ? count + 1 : 1;
        }

        foreach (var person in model.People)
        {
            var canonical = alias.TryGetValue(person.Key, out var mapped) ? mapped : person.Key;
            if (carryCount.TryGetValue(person.Key, out var direct))
                person.InProgressCount = direct;
            else if (carryCount.TryGetValue(canonical, out var mappedCount))
                person.InProgressCount = mappedCount;
        }

        var known = new HashSet<string>(model.People.Select(person => person.Key), StringComparer.Ordinal);
        foreach (var person in model.People.ToList())
        {
            if (alias.TryGetValue(person.Key, out var canonical))
                known.Add(canonical);
        }

        foreach (var (key, count) in carryCount)
        {
            if (!known.Add(key))
                continue;
            var sample = model.Carrying.FirstOrDefault(item => item.CloserKey == key);
            model.People.Add(new WeeklyPerson
            {
                Key = key,
                Name = sample?.CloserName ?? "Atanan bilinmiyor",
                InProgressCount = count
            });
        }
    }

    private async Task<IReadOnlySet<string>> GroupMemberIdsAsync(
        string groupName,
        string token,
        CancellationToken cancellationToken)
    {
        var groups = await KeeperGetAsync(
            $"Group?searchTerm={Uri.EscapeDataString(groupName)}&pageSize=20",
            token,
            cancellationToken);
        string? groupId = null;
        foreach (var group in ReadArray(groups, "groups"))
        {
            if (string.Equals(ReadString(group, "name"), groupName, StringComparison.Ordinal))
            {
                groupId = ReadString(group, "groupId");
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(groupId))
        {
            throw new OperationCoreException(
                "BRIEFING_GROUP",
                "The briefing group was not found.",
                $"{groupName} grubu bulunamadı.",
                404);
        }

        var users = await KeeperGetAsync(
            $"User?groupId={Uri.EscapeDataString(groupId)}&pageSize=100&isActive=true",
            token,
            cancellationToken);
        var members = new HashSet<string>(StringComparer.Ordinal);
        foreach (var user in ReadArray(users, "users"))
        {
            if (ReadBool(user, "isActive") == false)
                continue;
            var userId = ReadString(user, "userId");
            var sub = ReadString(user, "keycloakUserId");
            if (!string.IsNullOrWhiteSpace(userId))
                members.Add(userId);
            if (!string.IsNullOrWhiteSpace(sub))
                members.Add(sub);
        }

        return members;
    }

    private static DeliveryReportResponse KeepMembers(DeliveryReportResponse report, IReadOnlySet<string> members)
    {
        var items = report.Items.Where(row => Member(row.CloserId, members)).ToList();
        var produced = items.Where(row => !row.Rejected).ToList();
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var people = produced
            .GroupBy(row => row.CloserId ?? "", StringComparer.Ordinal)
            .Select(group =>
            {
                var sample = group.First();
                var pointed = group.Where(row => row.Points.HasValue).ToList();
                return new DeliveryPersonRow
                {
                    PersonId = sample.CloserId,
                    Name = string.IsNullOrWhiteSpace(sample.CloserName) ? sample.CloserId ?? "" : sample.CloserName!,
                    ClosedCount = group.Count(),
                    Points = pointed.Sum(row => row.Points!.Value),
                    UnpointedCount = group.Count(row => !row.Points.HasValue),
                    WorkspaceCount = group.Select(row => row.WorkspaceId).Distinct(StringComparer.Ordinal).Count()
                };
            })
            .OrderByDescending(row => row.Points)
            .ThenByDescending(row => row.ClosedCount)
            .ThenBy(row => row.Name, StringComparer.Create(culture, false))
            .ToList();

        var workspaces = report.Workspaces.Select(workspace =>
        {
            var rows = produced.Where(row => string.Equals(row.WorkspaceId, workspace.WorkspaceId, StringComparison.Ordinal)).ToList();
            var pointed = rows.Where(row => row.Points.HasValue).ToList();
            var top = rows
                .GroupBy(row => row.CloserId ?? "", StringComparer.Ordinal)
                .Select(group => new
                {
                    Id = group.Key,
                    Name = group.First().CloserName,
                    Points = group.Where(row => row.Points.HasValue).Sum(row => row.Points!.Value),
                    Count = group.Count()
                })
                .OrderByDescending(row => row.Points)
                .ThenByDescending(row => row.Count)
                .FirstOrDefault();
            return new DeliveryWorkspaceRow
            {
                WorkspaceId = workspace.WorkspaceId,
                Name = workspace.Name,
                ClosedCount = rows.Count,
                Points = pointed.Sum(row => row.Points!.Value),
                UnpointedCount = rows.Count(row => !row.Points.HasValue),
                CloserCount = rows.Select(row => row.CloserId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).Count(),
                TopCloserId = string.IsNullOrEmpty(top?.Id) ? null : top!.Id,
                TopCloserName = top == null ? null : top.Name,
                OpenCount = 0
            };
        }).ToList();

        return new DeliveryReportResponse
        {
            From = report.From,
            To = report.To,
            Summary = new DeliverySummary
            {
                ClosedCount = produced.Count,
                Points = produced.Where(row => row.Points.HasValue).Sum(row => row.Points!.Value),
                UnpointedCount = produced.Count(row => !row.Points.HasValue),
                CloserCount = produced.Select(row => row.CloserId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).Count(),
                RejectedCount = items.Count(row => row.Rejected),
                OpenCount = 0,
                OpenPoints = 0,
                OpenUnpointedCount = 0
            },
            People = people,
            Workspaces = workspaces,
            Items = items,
            Truncated = report.Truncated
        };
    }

    private async Task ApplyMemberOpenAsync(
        WeeklyDeckModel model,
        IReadOnlyList<string> workspaceIds,
        IReadOnlyDictionary<string, string> names,
        IReadOnlySet<string> members,
        string token,
        CancellationToken cancellationToken)
    {
        var rows = await ReadAllAsync(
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

        var count = 0;
        double points = 0;
        var byWorkspace = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (IsClosed(row))
                continue;
            var assignee = WorkItemDataHelper.GetPersonRefId(row, "assignee");
            if (!Member(assignee, members))
                continue;
            var workspaceId = WorkItemDataHelper.GetString(row, "workspaceId");
            if (string.IsNullOrWhiteSpace(workspaceId))
                workspaceId = WorkItemDataHelper.GetPersonRefId(row, "workspaceId") ?? "";
            count++;
            var scored = ReadPoints(row);
            if (scored.HasValue)
                points += scored.Value;
            if (!string.IsNullOrWhiteSpace(workspaceId))
                byWorkspace[workspaceId] = byWorkspace.TryGetValue(workspaceId, out var current) ? current + 1 : 1;
        }

        model.OpenCount = count;
        model.OpenPoints = points;
        foreach (var area in model.Areas)
        {
            var match = names.FirstOrDefault(pair => string.Equals(pair.Value, area.Name, StringComparison.Ordinal));
            area.OpenCount = !string.IsNullOrWhiteSpace(match.Key) && byWorkspace.TryGetValue(match.Key, out var open) ? open : 0;
        }
    }

    private static bool Member(string? id, IReadOnlySet<string> members) =>
        !string.IsNullOrWhiteSpace(id) && members.Contains(id);

    private async Task AddCelebrationsAsync(
        WeeklyDeckModel model,
        DateTime nextMonday,
        TimeZoneInfo zone,
        CultureInfo culture,
        string groupName,
        string token,
        CancellationToken cancellationToken)
    {
        var groups = await KeeperGetAsync(
            $"Group?searchTerm={Uri.EscapeDataString(groupName)}&pageSize=20",
            token,
            cancellationToken);
        string? groupId = null;
        foreach (var group in ReadArray(groups, "groups"))
        {
            if (string.Equals(ReadString(group, "name"), groupName, StringComparison.Ordinal))
            {
                groupId = ReadString(group, "groupId");
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(groupId))
        {
            throw new OperationCoreException(
                "BRIEFING_GROUP",
                "The briefing group was not found.",
                $"{groupName} grubu bulunamadı.",
                404);
        }

        var users = await KeeperGetAsync(
            $"User?groupId={Uri.EscapeDataString(groupId)}&pageSize=100&isActive=true",
            token,
            cancellationToken);
        var members = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var user in ReadArray(users, "users"))
        {
            if (ReadBool(user, "isActive") == false)
                continue;
            var name = $"{ReadString(user, "firstName")} {ReadString(user, "lastName")}".Trim();
            var userId = ReadString(user, "userId");
            var sub = ReadString(user, "keycloakUserId");
            if (!string.IsNullOrWhiteSpace(userId))
                members[userId] = name;
            if (!string.IsNullOrWhiteSpace(sub))
                members[sub] = name;
        }

        var cards = await ReadAllAsync(
            "izin_personel",
            new Dictionary<string, object?>(),
            token,
            cancellationToken);
        var birthdays = new List<(string Sort, WeeklyCelebration Item)>();
        var anniversaries = new List<(string Sort, WeeklyCelebration Item)>();
        foreach (var card in cards)
        {
            var status = WorkItemDataHelper.GetString(card, "durum");
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "calisiyor", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.IsNullOrWhiteSpace(WorkItemDataHelper.GetString(card, "cikisTarihi")))
                continue;
            var memberId = WorkItemDataHelper.GetPersonRefId(card, "keeperKisiId");
            if (string.IsNullOrWhiteSpace(memberId) || !members.TryGetValue(memberId, out var memberName))
                continue;
            var name = $"{WorkItemDataHelper.GetString(card, "ad")} {WorkItemDataHelper.GetString(card, "soyad")}".Trim();
            if (string.IsNullOrWhiteSpace(name))
                name = memberName;
            if (string.IsNullOrWhiteSpace(name))
                continue;

            var birth = CardDate(WorkItemDataHelper.GetString(card, "dogumTarihi"), zone);
            var birthHit = birth == null ? null : WeekHit(birth.Value, nextMonday);
            if (birthHit != null)
            {
                birthdays.Add((birthHit.Value.ToString("MMdd", CultureInfo.InvariantCulture), new WeeklyCelebration
                {
                    Name = name,
                    When = birthHit.Value.ToString("d MMMM", culture)
                }));
            }

            var hired = CardDate(WorkItemDataHelper.GetString(card, "iseGiris"), zone);
            var hiredHit = hired == null ? null : WeekHit(hired.Value, nextMonday);
            if (hiredHit != null)
            {
                var years = hiredHit.Value.Year - hired!.Value.Year;
                if (years >= 1)
                {
                    anniversaries.Add((hiredHit.Value.ToString("MMdd", CultureInfo.InvariantCulture), new WeeklyCelebration
                    {
                        Name = name,
                        When = hiredHit.Value.ToString("d MMMM", culture),
                        Note = $"{years}. yıl"
                    }));
                }
            }
        }

        model.Birthdays = birthdays.OrderBy(item => item.Sort, StringComparer.Ordinal).ThenBy(item => item.Item.Name, StringComparer.Create(culture, false)).Select(item => item.Item).ToList();
        model.Anniversaries = anniversaries.OrderBy(item => item.Sort, StringComparer.Ordinal).ThenBy(item => item.Item.Name, StringComparer.Create(culture, false)).Select(item => item.Item).ToList();
    }

    private async Task<List<string>> MemberEmailsAsync(string token, string groupName, CancellationToken cancellationToken)
    {
        var groups = await KeeperGetAsync(
            $"Group?searchTerm={Uri.EscapeDataString(groupName)}&pageSize=20",
            token,
            cancellationToken);
        string? groupId = null;
        foreach (var group in ReadArray(groups, "groups"))
        {
            if (string.Equals(ReadString(group, "name"), groupName, StringComparison.Ordinal))
            {
                groupId = ReadString(group, "groupId");
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(groupId))
            return [];

        var users = await KeeperGetAsync(
            $"User?groupId={Uri.EscapeDataString(groupId)}&pageSize=100&isActive=true",
            token,
            cancellationToken);
        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in ReadArray(users, "users"))
        {
            if (ReadBool(user, "isActive") == false)
                continue;
            var email = ReadString(user, "email");
            if (!string.IsNullOrWhiteSpace(email))
                emails.Add(email.Trim());
        }

        return emails.ToList();
    }

    private async Task<string> PublishDeckAsync(
        byte[] pptx,
        string weekLabel,
        string token,
        string parentFolderId,
        string deckName,
        string originalFileName,
        string description,
        string documentNo,
        CancellationToken cancellationToken)
    {
        var weekId = await EnsureFolderAsync(parentFolderId, weekLabel, token, cancellationToken);
        await DeleteNamedAsync(weekId, deckName, token, cancellationToken);
        var created = await DocumentSendAsync(HttpMethod.Post, "api/v1/resources/file", new
        {
            parentId = weekId,
            name = deckName,
            originalFileName,
            description,
            mimeType = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            extension = ".pptx",
            size = pptx.LongLength,
            content = Convert.ToBase64String(pptx),
            origin = "native",
            documentNo
        }, token, cancellationToken);
        var id = ReadString(created, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new OperationCoreException(
                "BRIEFING_UPLOAD",
                "Document service did not return a resource id.",
                "Sunum kimliği alınamadı.",
                502);
        }

        return id;
    }

    private async Task<string> EnsureFolderAsync(
        string parentId,
        string name,
        string token,
        CancellationToken cancellationToken)
    {
        var skip = 0;
        while (skip <= 1000)
        {
            var page = await DocumentGetAsync(
                $"api/v1/resources/children?parentId={Uri.EscapeDataString(parentId)}&skip={skip}&limit=100",
                token,
                cancellationToken);
            var items = ReadArray(page, "items").ToList();
            foreach (var item in items)
            {
                if (!string.Equals(ReadString(item, "name"), name, StringComparison.Ordinal))
                    continue;
                if (!string.Equals(ReadString(item, "type"), "folder", StringComparison.OrdinalIgnoreCase))
                    continue;
                var existing = ReadString(item, "id");
                if (!string.IsNullOrWhiteSpace(existing))
                    return existing;
            }

            if (items.Count < 100)
                break;
            skip += 100;
        }

        var created = await DocumentSendAsync(HttpMethod.Post, "api/v1/resources/folder", new
        {
            parentId,
            name
        }, token, cancellationToken);
        var id = ReadString(created, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new OperationCoreException(
                "BRIEFING_FOLDER",
                "Week folder was not created.",
                "Hafta klasörü oluşturulamadı.",
                502);
        }

        return id;
    }

    private async Task DeleteNamedAsync(
        string parentId,
        string name,
        string token,
        CancellationToken cancellationToken)
    {
        var page = await DocumentGetAsync(
            $"api/v1/resources/children?parentId={Uri.EscapeDataString(parentId)}&limit=100",
            token,
            cancellationToken);
        foreach (var item in ReadArray(page, "items"))
        {
            if (!string.Equals(ReadString(item, "name"), name, StringComparison.Ordinal))
                continue;
            var id = ReadString(item, "id");
            if (string.IsNullOrWhiteSpace(id))
                continue;
            await DocumentSendAsync(HttpMethod.Delete, $"api/v1/resources/{id}?force=true", null, token, cancellationToken);
        }
    }

    private async Task<List<Dictionary<string, object?>>> ReadAllAsync(
        string dataset,
        object match,
        string token,
        CancellationToken cancellationToken)
    {
        var all = new List<Dictionary<string, object?>>();
        var skip = 0;
        while (skip <= 4000)
        {
            var page = await _data.QueryPageAsync(
                dataset,
                match,
                $"skip={skip}&limit=1000&expand=false",
                token,
                cancellationToken);
            all.AddRange(page.Items);
            if (page.Items.Count < 1000)
                break;
            skip += 1000;
        }

        return all;
    }

    private async Task<JsonElement> KeeperGetAsync(string path, string token, CancellationToken cancellationToken)
    {
        var baseUrl = (_settings.Actors.MngKeeper ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            throw new OperationCoreException(
                "KEEPER_CONFIG",
                "Keeper address is not configured.",
                "Keeper adresi yok.",
                500);
        }

        var client = _httpClientFactory.CreateClient("MngKeeper");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new OperationCoreException(
                "KEEPER_FAILED",
                $"Keeper returned {(int)response.StatusCode}.",
                "Kullanıcı listesi alınamadı.",
                502);
        }

        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private async Task<JsonElement> KeeperPostAsync(
        string path,
        object payload,
        string token,
        CancellationToken cancellationToken)
    {
        var baseUrl = (_settings.Actors.MngKeeper ?? "").Trim().TrimEnd('/');
        var client = _httpClientFactory.CreateClient("MngKeeper");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/{path}")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new OperationCoreException(
                "KEEPER_FAILED",
                $"Keeper returned {(int)response.StatusCode}.",
                "Kişi adları alınamadı.",
                502);
        }

        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private async Task<JsonElement> DocumentGetAsync(string path, string token, CancellationToken cancellationToken)
    {
        return await DocumentSendAsync(HttpMethod.Get, path, null, token, cancellationToken);
    }

    private async Task<JsonElement> DocumentSendAsync(
        HttpMethod method,
        string path,
        object? payload,
        string token,
        CancellationToken cancellationToken)
    {
        var baseUrl = _settings.WeeklyBriefing.DocumentBaseUrl.Trim().TrimEnd('/');
        var client = _httpClientFactory.CreateClient("MngDocument");
        using var request = new HttpRequestMessage(method, $"{baseUrl}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (payload != null)
            request.Content = JsonContent.Create(payload, options: JsonOptions);
        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Document call failed. Status={Status} Path={Path}", (int)response.StatusCode, path);
            throw new OperationCoreException(
                "DOCUMENT_FAILED",
                $"Document service returned {(int)response.StatusCode}.",
                "Sunum klasöre yazılamadı.",
                502);
        }

        if (string.IsNullOrWhiteSpace(body))
            return default;
        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private static string MailBody(string heading, WeeklyDeckModel model, string link)
    {
        var encoded = System.Net.WebUtility.HtmlEncode(Sentence(model));
        var href = System.Net.WebUtility.HtmlEncode(link);
        var title = System.Net.WebUtility.HtmlEncode(heading);
        return $"""
            <p>{title}</p>
            <p>{encoded}</p>
            <p><a href="{href}">Sunumu aç</a></p>
            <p>Bu sunum MonitraNG tarafından oluşturuldu.</p>
            """;
    }

    private static string MailOfficesBody(string heading, IReadOnlyList<WeeklyOfficeBrief> offices, string link)
    {
        var title = System.Net.WebUtility.HtmlEncode(heading);
        var href = System.Net.WebUtility.HtmlEncode(link);
        var lines = string.Join("", offices.Select(office =>
            $"<p>{System.Net.WebUtility.HtmlEncode(office.Name)}: {System.Net.WebUtility.HtmlEncode(Sentence(office.Model))}</p>"));
        return $"""
            <p>{title}</p>
            {lines}
            <p><a href="{href}">Sunumu aç</a></p>
            <p>Bu sunum MonitraNG tarafından oluşturuldu.</p>
            """;
    }

    private static string Sentence(WeeklyDeckModel model)
    {
        var same = Math.Abs(model.Points - model.PreviousPoints) < 0.05;
        return same
            ? $"{model.ClosedCount} iş kapandı, {FormatNumber(model.Points)} puan. Geçen haftayla aynı."
            : $"{model.ClosedCount} iş kapandı, {FormatNumber(model.Points)} puan. Geçen hafta {FormatNumber(model.PreviousPoints)} puandı.";
    }

    private static string FormatNumber(double value)
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var rounded = Math.Round(value, 1, MidpointRounding.AwayFromZero);
        if (Math.Abs(rounded - Math.Truncate(rounded)) < 0.05)
            return Math.Truncate(rounded).ToString("0", culture);
        return rounded.ToString("0.0", culture);
    }

    private static string PersonKey(string? id, string? name)
    {
        if (!string.IsNullOrWhiteSpace(id))
            return id;
        if (!string.IsNullOrWhiteSpace(name))
            return "name:" + name;
        return "unknown";
    }

    private static string WeekLabel(DateTime weekMonday, CultureInfo culture)
    {
        var friday = weekMonday.AddDays(4);
        if (weekMonday.Month == friday.Month && weekMonday.Year == friday.Year)
            return $"{weekMonday.Day}–{friday.ToString("d MMMM yyyy", culture)}";
        return $"{weekMonday.ToString("d MMMM", culture)} – {friday.ToString("d MMMM yyyy", culture)}";
    }

    private static DateTime ToUtc(DateTime unspecifiedLocal, TimeZoneInfo zone)
    {
        var local = DateTime.SpecifyKind(unspecifiedLocal, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    private static DateTime? CardDate(string? raw, TimeZoneInfo zone)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        if (!DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))
            return null;
        if (raw.Length <= 10 || !raw.Contains('T'))
            return parsed.Date;
        var dto = parsed.Kind == DateTimeKind.Utc
            ? new DateTimeOffset(parsed, TimeSpan.Zero)
            : new DateTimeOffset(parsed);
        return TimeZoneInfo.ConvertTime(dto, zone).Date;
    }

    private static DateTime? WeekHit(DateTime source, DateTime weekMonday)
    {
        for (var i = 0; i < 7; i++)
        {
            var day = weekMonday.AddDays(i);
            if (source.Month == day.Month && source.Day == day.Day)
                return day;
        }

        return null;
    }

    private static string SpanLabel(DateTime start, DateTime end, CultureInfo culture)
    {
        if (start.Month == end.Month && start.Year == end.Year)
            return $"{start.Day}–{end.ToString("d MMMM yyyy", culture)}";
        return $"{start.ToString("d MMMM", culture)} – {end.ToString("d MMMM yyyy", culture)}";
    }

    private static bool IsClosed(IReadOnlyDictionary<string, object?> row)
    {
        if (!row.TryGetValue("closedAt", out var value) || value == null)
            return false;
        if (value is JsonElement element && element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return false;
        return !string.IsNullOrWhiteSpace(WorkItemDataHelper.GetString(row, "closedAt"));
    }

    private static double? ReadPoints(IReadOnlyDictionary<string, object?> row)
    {
        if (!row.TryGetValue("storyPoints", out var value) || value == null)
            return null;
        return value switch
        {
            double number => number,
            float number => number,
            decimal number => (double)number,
            int number => number,
            long number => number,
            JsonElement element when element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var parsed) => parsed,
            JsonElement element when element.ValueKind == JsonValueKind.String
                && double.TryParse(element.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var text) => text,
            JsonElement element when element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => double.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var fallback) ? fallback : null
        };
    }

    private static IEnumerable<JsonElement> ReadArray(JsonElement root, string name)
    {
        if (root.ValueKind == JsonValueKind.Array)
            return root.EnumerateArray().ToArray();
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array)
            return items.EnumerateArray().ToArray();
        if (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("data", out var data)
            && data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty(name, out var nested)
            && nested.ValueKind == JsonValueKind.Array)
            return nested.EnumerateArray().ToArray();
        return Array.Empty<JsonElement>();
    }

    private static string ReadString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
            return "";
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
    }

    private static bool? ReadBool(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static TimeZoneInfo Istanbul()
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

        throw new OperationCoreException(
            "TIMEZONE",
            "Europe/Istanbul is not available.",
            "İstanbul saat dilimi yok.",
            500);
    }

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
            "The weekly briefing is limited to management.",
            "Bu brifingi Yonetim, yöneticiler ve admins üretir.",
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
}
