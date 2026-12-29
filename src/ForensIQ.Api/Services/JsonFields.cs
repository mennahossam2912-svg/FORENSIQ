using System.Text.Json;

namespace ForensIQ.Api.Services;

/// <summary>
/// Small tolerant readers for the JSON payloads stored on forensic rows
/// (NormalizedArtifact.DataJson, ForensicFinding.ProvenanceJson). Malformed input
/// yields empty results instead of throwing — stored forensic text is untrusted.
/// </summary>
internal static class JsonFields
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Reads a top-level string-array property such as "artifactReferences" or "indicators".</summary>
    public static string[] ReadStringArray(string? json, string propertyName, int maxItems = 50)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty(propertyName, out var array) ||
                array.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return array.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .Where(value => value.Length > 0)
                .Take(maxItems)
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// Parses NormalizedArtifact.DataJson ({ "indicators": [...], "data": {...} }) and returns
    /// the inner "data" object plus the indicators list. Returns null when malformed.
    /// </summary>
    public static (IReadOnlyList<string> Indicators, JsonElement Data)? ParseArtifactData(string? dataJson)
    {
        if (string.IsNullOrWhiteSpace(dataJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(dataJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var indicators = root.TryGetProperty("indicators", out var indicatorArray) &&
                             indicatorArray.ValueKind == JsonValueKind.Array
                ? indicatorArray.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!)
                    .Where(value => value.Length > 0)
                    .Take(20)
                    .ToArray()
                : [];

            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                return (indicators, default);
            }

            return (indicators, data.Clone());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Serializes an object to compact camelCase JSON for snapshot/provenance storage.</summary>
    public static string Serialize(object value) => JsonSerializer.Serialize(value, Options);
}
