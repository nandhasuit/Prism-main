using System.Text;
using Prism.Pipeline.Core.Readers.Base;

namespace Prism.Pipeline.Core.Readers;

/// <summary>
/// Reads CSV files using a built-in RFC 4180-compliant parser (no third-party dependency).
/// Assumes the first row is a header. Handles quoted fields and embedded commas/newlines.
/// </summary>
public sealed class CsvFileReader : FileReaderBase
{
    public override IReadOnlyList<string> SupportedExtensions { get; } = [".csv"];

    protected override async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadCoreAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        string lines = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
        List<List<string>> rows = ParseCsv(lines);

        if (rows.Count == 0)
            return [];

        List<string> headers = rows[0];
        List<IReadOnlyDictionary<string, string>> records = new List<IReadOnlyDictionary<string, string>>(rows.Count - 1);

        for (int i = 1; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Dictionary<string, string> row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < headers.Count; j++)
            {
                row[headers[j]] = j < rows[i].Count ? rows[i][j] : string.Empty;
            }
            records.Add(row);
        }

        return records;
    }

    /// <summary>
    /// RFC 4180-compliant CSV parser. Returns a list of rows, each row a list of fields.
    /// Handles double-quoted fields containing commas, newlines, and escaped quotes ("").
    /// </summary>
    private static List<List<string>> ParseCsv(string content)
    {
        List<List<string>> rows = [];
        List<string> currentRow = [];
        StringBuilder currentField = new StringBuilder();
        bool inQuotes = false;
        int i = 0;

        while (i < content.Length)
        {
            char c = content[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    // Peek ahead: "" = escaped quote
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        currentField.Append('"');
                        i += 2;
                        continue;
                    }
                    inQuotes = false;
                }
                else
                {
                    currentField.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                }
                else if (c == '\n' || (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n'))
                {
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();

                    if (currentRow.Any(f => !string.IsNullOrEmpty(f)))
                        rows.Add(currentRow);

                    currentRow = [];

                    if (c == '\r') i++; // skip \n in \r\n
                }
                else if (c == '\r')
                {
                    // lone \r
                    currentRow.Add(currentField.ToString());
                    currentField.Clear();
                    if (currentRow.Any(f => !string.IsNullOrEmpty(f)))
                        rows.Add(currentRow);
                    currentRow = [];
                }
                else
                {
                    currentField.Append(c);
                }
            }

            i++;
        }

        // Handle last field/row (file may not end with newline)
        currentRow.Add(currentField.ToString());
        if (currentRow.Any(f => !string.IsNullOrEmpty(f)))
            rows.Add(currentRow);

        return rows;
    }
}
