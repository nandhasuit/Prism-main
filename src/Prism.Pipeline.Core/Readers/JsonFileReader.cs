using System.Text.Json;
using Prism.Pipeline.Core.Readers.Base;

namespace Prism.Pipeline.Core.Readers;

/// <summary>
/// Reads JSON files. Supports both a top-level array and an object wrapping
/// an array (e.g. { "members": [ ... ] }).
/// </summary>
public sealed class JsonFileReader : FileReaderBase
{
    public override IReadOnlyList<string> SupportedExtensions { get; } = [".json"];

    protected override async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadCoreAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(filePath);
        using JsonDocument doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        JsonElement arrayElement = doc.RootElement.ValueKind switch
        {
            JsonValueKind.Array => doc.RootElement,
            JsonValueKind.Object => FindFirstArray(doc.RootElement),
            _ => throw new InvalidDataException($"JSON root must be an array or an object containing an array: {filePath}")
        };

        List<IReadOnlyDictionary<string, string>> records = [];

        foreach (JsonElement element in arrayElement.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            records.Add(FlattenElement(element));
        }

        return records;
    }

    private static JsonElement FindFirstArray(JsonElement obj)
    {
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Array)
                return prop.Value;
        }
        throw new InvalidDataException("No array property found in JSON object root.");
    }

    /// <summary>
    /// Flattens a single JSON object to string key-value pairs.
    /// Nested objects are dot-notated (e.g. "address.city").
    /// </summary>
    private static Dictionary<string, string> FlattenElement(
        JsonElement element,
        string prefix = "")
    {
        Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (JsonProperty prop in element.EnumerateObject())
        {
            string key = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";

            if (prop.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (KeyValuePair<string, string> nested in FlattenElement(prop.Value, key))
                    result[nested.Key] = nested.Value;
            }
            else
            {
                result[key] = prop.Value.ValueKind == JsonValueKind.Null
                    ? string.Empty
                    : prop.Value.ToString();
            }
        }

        return result;
    }
}
