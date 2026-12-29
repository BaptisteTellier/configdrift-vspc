using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BaptisteTellier.Plugin.ConfigDrift.Scanning;

public enum FieldOperation
{
    Changed,
    Added,
    Removed,
}

/// <summary>One difference inside an object. <c>Added</c> and <c>Removed</c> are about an entry of a list.</summary>
public sealed record FieldChange(string Path, FieldOperation Operation, string? Before, string? After);

/// <summary>
/// Compares two versions of an object by meaning and not by text: the order of a list does not matter, an entry of a list
/// is found by its id, and nothing, null, false and an empty list are the same, because the revisions differ there.
/// </summary>
public static class ConfigDiff
{
    private const int MaxValue = 500;

    private static readonly string[] Identities = ["objectId", "id", "uniqueId", "urn", "extentId", "jobId", "componentName", "day"];

    public static IReadOnlyList<FieldChange> Compare(JsonNode? before, JsonNode? after, IReadOnlyDictionary<string, string>? names = null)
    {
        var changes = new List<FieldChange>();
        Walk(before, after, "", names ?? new Dictionary<string, string>(), changes);
        return changes;
    }

    /// <summary>"storage.retentionPolicy.quantity" as a person reads it: "Storage / Retention policy / Quantity".</summary>
    public static string Label(string path)
    {
        var label = new StringBuilder(path.Length + 16);
        var inName = false;
        var start = true;
        for (var index = 0; index < path.Length; index++)
        {
            var character = path[index];
            if (inName)
            {
                // The name of an entry stays as it is.
                if (character == '\u0002')
                    inName = false;
                else
                    label.Append(character);
                continue;
            }

            switch (character)
            {
                case '\u0001':
                    inName = true;
                    label.Append(" / ");
                    start = true;
                    break;
                case '.':
                    label.Append(" / ");
                    start = true;
                    break;
                default:
                    if (start)
                        label.Append(char.ToUpperInvariant(character));
                    else if (char.IsUpper(character) && !char.IsUpper(path[index - 1]))
                        label.Append(' ').Append(index + 1 < path.Length && char.IsUpper(path[index + 1]) ? character : char.ToLowerInvariant(character));
                    else
                        label.Append(character);
                    start = false;
                    break;
            }
        }

        return label.ToString();
    }

    private static void Walk(JsonNode? before, JsonNode? after, string path, IReadOnlyDictionary<string, string> names, List<FieldChange> changes)
    {
        if (before is JsonArray || after is JsonArray)
        {
            WalkList(before as JsonArray ?? [], after as JsonArray ?? [], path, names, changes);
            return;
        }

        if (before is JsonObject || after is JsonObject)
        {
            var (old, current) = (before as JsonObject, after as JsonObject);
            foreach (var name in (old?.Select(pair => pair.Key) ?? []).Union(current?.Select(pair => pair.Key) ?? []).Order(StringComparer.Ordinal))
                Walk(old?[name], current?[name], path.Length == 0 ? name : $"{path}.{name}", names, changes);
            return;
        }

        var (from, to) = (Scalar(before), Scalar(after));
        if ((from ?? "false") != (to ?? "false") && (from ?? "") != (to ?? ""))
            changes.Add(new FieldChange(path, FieldOperation.Changed, Show(from, names), Show(to, names)));
    }

    private static void WalkList(JsonArray before, JsonArray after, string path, IReadOnlyDictionary<string, string> names, List<FieldChange> changes)
    {
        var (old, current) = (Index(before), Index(after));
        foreach (var (key, item) in old)
        {
            if (current.TryGetValue(key, out var same))
            {
                if (item is JsonObject)
                    Walk(item, same, $"{path}\u0001{Name(item, names)}\u0002", names, changes);
            }
            else
            {
                changes.Add(new FieldChange(path, FieldOperation.Removed, Name(item, names), null));
            }
        }

        foreach (var (key, item) in current.Where(pair => !old.ContainsKey(pair.Key)))
            changes.Add(new FieldChange(path, FieldOperation.Added, null, Name(item, names)));
    }

    private static Dictionary<string, JsonNode?> Index(JsonArray items)
    {
        var index = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var key = item is JsonObject entry ? Identity(entry) ?? entry.ToJsonString() : Scalar(item) ?? "";
            // Two entries with one id, such as the same machine with two disks: both stay.
            var unique = key;
            for (var number = 2; !index.TryAdd(unique, item); number++)
                unique = $"{key}#{number}";
        }

        return index;
    }

    private static string? Identity(JsonObject entry)
    {
        foreach (var name in Identities)
        {
            if (Scalar(entry[name]) is { Length: > 0 } value)
                return value;
        }

        if (Scalar(entry["name"]) is { Length: > 0 } own)
            return $"{Scalar(entry["hostName"])}/{own}";

        // Such as { vmObject: { ... }, disksToProcess: ... }.
        return entry.Select(pair => pair.Value).OfType<JsonObject>().Select(Identity).FirstOrDefault(identity => identity is not null);
    }

    private static string Name(JsonNode? item, IReadOnlyDictionary<string, string> names)
    {
        if (item is not JsonObject entry)
            return Show(Scalar(item), names) ?? "";

        var name = Scalar(entry["name"]) ?? Scalar(entry["componentName"]) ?? Scalar(entry["day"]);
        if (name is not null)
            return Cut(name);
        if (entry.Select(pair => pair.Value).OfType<JsonObject>().FirstOrDefault() is { } inner && Scalar(inner["name"]) is { } innerName)
            return Cut(innerName);
        return Show(Identity(entry), names) ?? Cut(entry.ToJsonString());
    }

    /// <summary>A reference to another object is an id, which tells nobody anything. Its name does.</summary>
    private static string? Show(string? value, IReadOnlyDictionary<string, string> names) =>
        value is null ? null : names.TryGetValue(value, out var name) ? Cut(name) : Cut(value);

    private static string? Scalar(JsonNode? node)
    {
        if (node is not JsonValue value)
            return null;
        return value.GetValueKind() switch
        {
            JsonValueKind.String => value.GetValue<string>(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => decimal.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number.ToString("0.############", CultureInfo.InvariantCulture) : value.ToJsonString(),
            _ => null,
        };
    }

    private static string Cut(string text) => text.Length <= MaxValue ? text : text[..(MaxValue - 1)] + "…";
}
