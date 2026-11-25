using System.Text.Json;

namespace MngOperations.Application.Approvals;

/// <summary>
/// İzin talebinde kim neyi görür. Çalışma alanı öneki IZN ise geçerlidir.
/// IK ve Yonetim her kaydı görür. Yönetici kendini ve altındaki kişileri görür.
/// Personel yalnız kendi talebini görür.
/// </summary>
public static class LeaveVisibility
{
    public const string Prefix = "IZN";
    public const string PersonField = "izin_personelId";
    public const string SeatField = "izin_onayMevki";
    public const string ApprovalStateName = "IZN - Yonetici onayi";
    public const string SettingsDataset = "izin_ayarlar";
    public const string SubmitTransition = "gonder";

    public static bool Applies(string? workItemKeyPrefix) =>
        string.Equals(workItemKeyPrefix?.Trim(), Prefix, StringComparison.OrdinalIgnoreCase);

    public static bool CanSee(LeaveAudienceScope scope, string? personId)
    {
        if (!scope.Applies || scope.SeeAll)
            return true;

        return !string.IsNullOrWhiteSpace(personId)
            && scope.VisiblePersonIds.Contains(personId.Trim());
    }

    public static Dictionary<string, object?>? Match(LeaveAudienceScope scope)
    {
        if (!scope.Applies || scope.SeeAll)
            return null;

        if (scope.VisiblePersonIds.Count == 0)
            return new Dictionary<string, object?> { ["__dataId"] = "__none__" };

        return new Dictionary<string, object?>
        {
            [$"extraFields.{PersonField}"] = new Dictionary<string, object?>
            {
                ["$in"] = scope.VisiblePersonIds.Cast<object?>().ToList()
            }
        };
    }

    public static string? ReadRef(object? value)
    {
        switch (value)
        {
            case null:
                return null;
            case string text:
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            case JsonElement el:
                return ReadElement(el);
            case IReadOnlyDictionary<string, object?> map:
                return MapId(key => map.TryGetValue(key, out var id) ? id : null);
            case System.Collections.IDictionary map:
                return MapId(key => map.Contains(key) ? map[key] : null);
            case System.Collections.IEnumerable list when value is not string:
                foreach (var item in list)
                {
                    var id = ReadRef(item);
                    if (!string.IsNullOrWhiteSpace(id))
                        return id;
                }
                return null;
            default:
                return null;
        }
    }

    private static string? ReadElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var text = element.GetString();
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            case JsonValueKind.Object:
                foreach (var key in new[] { "__dataId", "dataId", "id", "userId" })
                {
                    if (element.TryGetProperty(key, out var id)
                        && id.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(id.GetString()))
                    {
                        return id.GetString()!.Trim();
                    }
                }
                return null;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    var id = ReadElement(item);
                    if (!string.IsNullOrWhiteSpace(id))
                        return id;
                }
                return null;
            default:
                return null;
        }
    }

    private static string? MapId(Func<string, object?> read)
    {
        foreach (var key in new[] { "__dataId", "dataId", "id", "userId" })
        {
            var id = ReadRef(read(key));
            if (!string.IsNullOrWhiteSpace(id))
                return id;
        }

        return null;
    }
}

public sealed class LeaveAudienceScope
{
    public static LeaveAudienceScope Open { get; } = new() { Applies = false, SeeAll = true };

    public bool Applies { get; init; }
    public bool SeeAll { get; init; }
    public string? PersonId { get; init; }
    public IReadOnlySet<string> VisiblePersonIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public bool Restricted => Applies && !SeeAll;
}
