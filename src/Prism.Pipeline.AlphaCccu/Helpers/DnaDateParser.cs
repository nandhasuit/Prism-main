using System.Globalization;

namespace Prism.Pipeline.AlphaCccu.Helpers;

/// <summary>
/// Parses date values from the DNA (Fiserv) XLSX export.
/// The export contains a mix of MM/dd/yyyy string dates and OLE Automation serial integers
/// (e.g. 38018, 43405). Both formats are handled transparently.
/// </summary>
public static class DnaDateParser
{
    private static readonly string[] StringFormats =
    [
        "MM/dd/yyyy",
        "M/d/yyyy",
        "yyyy-MM-dd",
        "M/d/yy"
    ];

    /// <summary>
    /// Parses a non-nullable date. Throws <see cref="FormatException"/> when the value
    /// is null, empty, or cannot be parsed.
    /// </summary>
    public static DateOnly Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new FormatException("Cannot parse date from null or empty string.");

        string trimmed = value.Trim();

        // OLE Automation serial: purely numeric (integer part only)
        if (double.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out double oaDate)
            && !trimmed.Contains('/', StringComparison.Ordinal)
            && !trimmed.Contains('-', StringComparison.Ordinal))
        {
            return DateOnly.FromDateTime(DateTime.FromOADate(oaDate));
        }

        // String-formatted date
        if (DateOnly.TryParseExact(trimmed, StringFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly result))
        {
            return result;
        }

        throw new FormatException($"Cannot parse date '{value}'. Expected MM/dd/yyyy, yyyy-MM-dd, or OLE serial.");
    }

    /// <summary>
    /// Parses a nullable date. Returns <c>null</c> when the value is null, empty,
    /// or cannot be parsed.
    /// </summary>
    public static DateOnly? ParseNullable(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string trimmed = value.Trim();

        // OLE Automation serial
        if (double.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out double oaDate)
            && !trimmed.Contains('/', StringComparison.Ordinal)
            && !trimmed.Contains('-', StringComparison.Ordinal))
        {
            return DateOnly.FromDateTime(DateTime.FromOADate(oaDate));
        }

        // String-formatted date
        if (DateOnly.TryParseExact(trimmed, StringFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly result))
        {
            return result;
        }

        return null;
    }
}
