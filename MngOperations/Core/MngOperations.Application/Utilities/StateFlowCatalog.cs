using System.Text.Json;
using MngOperations.Application.Exceptions;

namespace MngOperations.Application.Utilities;

public static class StateFlowCatalog
{
    public static JsonElement? FindTransition(JsonElement? transitions, string transitionKey, string fromStateId)
    {
        if (transitions is not { ValueKind: JsonValueKind.Array })
            return null;

        foreach (var item in transitions.Value.EnumerateArray())
        {
            var key = GetString(item, "transitionKey");
            var from = GetString(item, "fromStateId");

            if (string.Equals(key, transitionKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(from, fromStateId, StringComparison.Ordinal))
            {
                return item;
            }
        }

        return null;
    }

    public static IReadOnlyList<JsonElement> ListFromState(JsonElement? transitions, string fromStateId)
    {
        if (transitions is not { ValueKind: JsonValueKind.Array })
            return Array.Empty<JsonElement>();

        return transitions.Value.EnumerateArray()
            .Where(t => string.Equals(GetString(t, "fromStateId"), fromStateId, StringComparison.Ordinal))
            .ToList();
    }

    public static string? GetToStateId(JsonElement transition) => GetString(transition, "toStateId");

    public static JsonElement? GetPermissions(JsonElement transition)
    {
        if (transition.TryGetProperty("permissions", out var permissions)
            && permissions.ValueKind == JsonValueKind.Object)
        {
            return permissions;
        }

        return null;
    }

    public static IReadOnlyList<string> GetPermissionGroups(JsonElement? permissions)
    {
        if (permissions is not { ValueKind: JsonValueKind.Object })
            return Array.Empty<string>();

        if (!permissions.Value.TryGetProperty("groups", out var groups))
            return Array.Empty<string>();

        return GroupListParser.Parse(groups);
    }

    /// <summary>
    /// Talep alanı doluysa o mevki kullanılır. Alan yoksa geçişteki sabit mevki kullanılır.
    /// mevkiFallback false ise koltuk veya oturan yokken grup yolu açılmaz.
    /// </summary>
    public static MevkiChoice ReadMevkiChoice(JsonElement transition, IReadOnlyDictionary<string, object?>? workItem)
    {
        var permissions = GetPermissions(transition);
        var fallback = PermissionFlag(permissions, "mevkiFallback", true);
        var field = PermissionText(permissions, "mevkiField");
        if (!string.IsNullOrWhiteSpace(field))
        {
            var fromItem = workItem == null
                ? null
                : RelationId(WorkItemDataHelper.GetFieldValue(workItem, field));
            return new MevkiChoice(true, !string.IsNullOrWhiteSpace(fromItem), fromItem, fallback);
        }

        var fixedId = PermissionText(permissions, "mevkiId");
        return string.IsNullOrWhiteSpace(fixedId)
            ? new MevkiChoice(false, false, null, true)
            : new MevkiChoice(true, true, fixedId, fallback);
    }

    public readonly record struct MevkiChoice(bool Configured, bool UseSeat, string? SeatId, bool FallbackToGroups);

    private static string? PermissionText(JsonElement? permissions, string name)
    {
        if (permissions is not { ValueKind: JsonValueKind.Object })
            return null;

        if (permissions.Value.TryGetProperty(name, out var prop))
            return Text(prop);

        if (name.Length > 0)
        {
            var pascal = char.ToUpperInvariant(name[0]) + name[1..];
            if (permissions.Value.TryGetProperty(pascal, out prop))
                return Text(prop);
        }

        return null;
    }

    private static bool PermissionFlag(JsonElement? permissions, string name, bool fallback)
    {
        if (permissions is not { ValueKind: JsonValueKind.Object })
            return fallback;

        if (!permissions.Value.TryGetProperty(name, out var prop) && name.Length > 0)
        {
            var pascal = char.ToUpperInvariant(name[0]) + name[1..];
            if (!permissions.Value.TryGetProperty(pascal, out prop))
                return fallback;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback
        };
    }

    private static string? Text(JsonElement prop)
    {
        if (prop.ValueKind != JsonValueKind.String)
            return null;
        var value = prop.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? RelationId(object? value)
    {
        switch (value)
        {
            case null:
                return null;
            case string text:
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            case JsonElement el when el.ValueKind == JsonValueKind.String:
                return string.IsNullOrWhiteSpace(el.GetString()) ? null : el.GetString()!.Trim();
            case JsonElement el when el.ValueKind == JsonValueKind.Object:
                return ObjectId(el);
            case IDictionary<string, object?> map:
                return MapId(key => map.TryGetValue(key, out var id) ? id : null);
            case System.Collections.IDictionary map:
                return MapId(key => map.Contains(key) ? map[key] : null);
            default:
                return null;
        }
    }

    private static string? MapId(Func<string, object?> read)
    {
        foreach (var key in new[] { "__dataId", "dataId", "id" })
        {
            var id = read(key);
            if (id != null && !string.IsNullOrWhiteSpace(id.ToString()))
                return id.ToString()!.Trim();
        }

        return null;
    }

    private static string? ObjectId(JsonElement element)
    {
        foreach (var key in new[] { "__dataId", "dataId", "id" })
        {
            if (element.TryGetProperty(key, out var id)
                && id.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(id.GetString()))
            {
                return id.GetString()!.Trim();
            }
        }

        return null;
    }

    public static void EnsureTransitionValid(JsonElement transition, string transitionKey, string workItemStateId)
    {
        var from = GetString(transition, "fromStateId");
        if (!string.Equals(from, workItemStateId, StringComparison.Ordinal))
        {
            throw new OperationCoreException(
                "TRANSITION_INVALID_STATE",
                $"Work item is not in the required state for transition '{transitionKey}'.",
                $"İş kaydı '{transitionKey}' transition'ı için uygun state'te değil.",
                400);
        }
    }

    public static IReadOnlyList<string> GetRequiredFields(JsonElement transition)
    {
        if (!transition.TryGetProperty("requiredFields", out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var list = new List<string>();
        foreach (var item in fields.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                    list.Add(s);
            }
        }

        return list;
    }

    public static bool RequiresComment(JsonElement transition)
    {
        if (!transition.TryGetProperty("requireComment", out var flag))
            return false;

        return flag.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => bool.TryParse(flag.GetString(), out var parsed) && parsed,
            _ => false
        };
    }

    public static void EnsureComment(JsonElement transition, string? comment)
    {
        if (!RequiresComment(transition) || !string.IsNullOrWhiteSpace(comment))
            return;

        throw new OperationCoreException(
            "TRANSITION_COMMENT_REQUIRED",
            "A note is required for this transition.",
            "Bu geçiş için not zorunludur.",
            400);
    }

    public static void EnsureRequiredFields(
        JsonElement transition,
        IReadOnlyDictionary<string, object?> workItem)
    {
        foreach (var field in GetRequiredFields(transition))
        {
            var value = WorkItemDataHelper.GetFieldValue(workItem, field);
            if (IsEmptyValue(value))
            {
                throw new OperationCoreException(
                    "TRANSITION_REQUIRED_FIELD",
                    $"Field '{field}' is required for this transition.",
                    $"Bu transition için '{field}' alanı zorunludur.",
                    400);
            }
        }
    }

    private static bool IsEmptyValue(object? value) =>
        value switch
        {
            null => true,
            string s => HtmlRichTextHelper.IsEffectivelyEmptyHtml(s),
            JsonElement el when el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined => true,
            JsonElement el when el.ValueKind == JsonValueKind.String =>
                HtmlRichTextHelper.IsEffectivelyEmptyHtml(el.GetString()),
            _ => false
        };

    public static string? GetStringProperty(JsonElement element, string name) => GetString(element, name);

    private static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var prop))
            return null;

        return prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
    }
}
