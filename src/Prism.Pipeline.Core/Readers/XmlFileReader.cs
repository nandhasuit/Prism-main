using System.Xml.Linq;
using Prism.Pipeline.Core.Readers.Base;

namespace Prism.Pipeline.Core.Readers;

/// <summary>
/// Reads XML files. Expects a root element containing repeated child elements
/// (one per record). Example:
/// <![CDATA[
/// <Members>
///   <Member><MemberId>1</MemberId><FirstName>Jane</FirstName></Member>
///   <Member><MemberId>2</MemberId><FirstName>John</FirstName></Member>
/// </Members>
/// ]]>
/// </summary>
public sealed class XmlFileReader : FileReaderBase
{
    public override IReadOnlyList<string> SupportedExtensions { get; } = [".xml"];

    protected override async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadCoreAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(filePath);
        XDocument doc = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken).ConfigureAwait(false);

        XElement root = doc.Root
            ?? throw new InvalidDataException($"XML document has no root element: {filePath}");

        // The repeating record elements are the direct children of the root.
        List<XElement> recordElements = root.Elements().ToList();

        List<IReadOnlyDictionary<string, string>> records = new List<IReadOnlyDictionary<string, string>>(recordElements.Count);

        foreach (XElement element in recordElements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            records.Add(FlattenElement(element));
        }

        return records;
    }

    /// <summary>
    /// Recursively flattens an XElement to dot-notated string key-value pairs.
    /// Attributes are included with "@" prefix (e.g. "@id").
    /// </summary>
    private static Dictionary<string, string> FlattenElement(XElement element, string prefix = "")
    {
        Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (XAttribute attr in element.Attributes())
        {
            string key = string.IsNullOrEmpty(prefix) ? $"@{attr.Name.LocalName}" : $"{prefix}.@{attr.Name.LocalName}";
            result[key] = attr.Value;
        }

        foreach (XElement child in element.Elements())
        {
            string childKey = string.IsNullOrEmpty(prefix)
                ? child.Name.LocalName
                : $"{prefix}.{child.Name.LocalName}";

            if (child.HasElements)
            {
                foreach (KeyValuePair<string, string> nested in FlattenElement(child, childKey))
                    result[nested.Key] = nested.Value;
            }
            else
            {
                result[childKey] = child.Value;
            }
        }

        // Leaf element with no children — use element name itself
        if (!element.HasElements && !element.HasAttributes && !string.IsNullOrEmpty(prefix))
            result[prefix] = element.Value;

        return result;
    }
}
