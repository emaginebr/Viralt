using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Viralt.Mcp.Api;

/// <summary>
/// Patch semantics of the <c>*_update</c> tools (contracts/mcp-tools.md): the tool reads the current
/// record, applies only the informed fields (non-null properties of the input) and sends the whole
/// object to the API <c>update</c> endpoint, which overwrites the row.
/// </summary>
public static class JsonPatch
{
    /// <summary>Serializer of the inputs: null properties are "not informed" and never sent.</summary>
    public static readonly JsonSerializerOptions InputOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>The informed (non-null) fields of <paramref name="changes"/> as a JSON object.</summary>
    public static JsonObject ToObject(object? changes)
    {
        if (changes == null)
            return new JsonObject();
        return JsonSerializer.SerializeToNode(changes, changes.GetType(), InputOptions) as JsonObject ?? new JsonObject();
    }

    /// <summary>Copy of <paramref name="current"/> with every key of <paramref name="changes"/> replaced.</summary>
    public static JsonObject Apply(JsonObject current, JsonObject changes)
    {
        var result = (JsonObject)current.DeepClone();
        foreach (var (key, value) in changes)
            result[key] = value?.DeepClone();
        return result;
    }

    /// <summary>Removes <paramref name="keys"/> (read-only fields that the update endpoint does not take).</summary>
    public static JsonObject Without(this JsonObject node, params string[] keys)
    {
        foreach (var key in keys)
            node.Remove(key);
        return node;
    }

    /// <summary>
    /// Rewrites the date keys as UTC wall-clock without offset (<c>yyyy-MM-ddTHH:mm:ss</c>): the API
    /// stores <c>timestamp without time zone</c> and Npgsql refuses <see cref="DateTimeKind.Utc"/> values.
    /// Values with an offset (<c>Z</c>, <c>-03:00</c>) are converted to UTC first.
    /// </summary>
    public static JsonObject NormalizeDates(this JsonObject node, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (node[key] is JsonValue value && value.TryGetValue(out string? text))
                // An empty string clears the date.
                node[key] = string.IsNullOrWhiteSpace(text) ? null : ToApiDate(text);
        }
        return node;
    }

    /// <summary>ISO 8601 → UTC wall-clock without offset; invalid → <see cref="ViraltApiException"/> INVALID_ARGUMENT.</summary>
    public static string ToApiDate(string iso)
    {
        if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            return parsed.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        throw ViraltApiException.InvalidArgument($"Invalid date '{iso}': use ISO 8601 in UTC, e.g. 2026-12-31T23:59:00Z.");
    }

    /// <summary>Converts a numeric key to its string form (REST DTOs that keep numbers as strings).</summary>
    public static JsonObject NumberToString(this JsonObject node, string key, string fallback)
    {
        node[key] = NumberText(node[key]) ?? fallback;
        return node;
    }

    /// <summary>
    /// Text of a string or number node, whatever backs it: a parsed <c>JsonElement</c> or a CLR value
    /// (<c>int</c>, <c>long</c>, <c>decimal</c>…) set directly by the tools. <c>TryGetValue&lt;long&gt;</c>
    /// fails for a node created from an <c>int</c>, so the JSON kind is used instead. Integral numbers
    /// are written without decimals; empty strings, booleans, objects and arrays → null.
    /// </summary>
    internal static string? NumberText(JsonNode? value)
    {
        if (value is not JsonValue v)
            return null;

        switch (v.GetValueKind())
        {
            case JsonValueKind.String:
                var s = v.GetValue<string>();
                return string.IsNullOrWhiteSpace(s) ? null : s;
            case JsonValueKind.Number:
                var raw = v.ToJsonString();
                return decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    ? decimal.Truncate(number).ToString(CultureInfo.InvariantCulture)
                    : raw;
            default:
                return null;
        }
    }

    /// <summary>Sets <paramref name="key"/> to <paramref name="value"/> when it is missing or null.</summary>
    public static JsonObject Default(this JsonObject node, string key, JsonNode? value)
    {
        if (node[key] == null)
            node[key] = value;
        return node;
    }
}
