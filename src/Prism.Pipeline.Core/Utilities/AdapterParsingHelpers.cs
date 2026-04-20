using System.Globalization;

namespace Prism.Pipeline.Core.Utilities;

/// <summary>
/// Stateless, shared parsing helpers for use by pipelines, mappers, and tests.
/// </summary>
public static class PipelineParsingHelpers
{
    /// <summary>
    /// Parses a date string using the supplied formats, then a culture-invariant fallback.
    /// Returns null if the value is blank or cannot be parsed.
    /// </summary>
    public static DateOnly? ParseDate(string? value, params string[] formats)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        string trimmed = value.Trim();
        foreach (string fmt in formats)
        {
            if (DateOnly.TryParseExact(trimmed, fmt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly date))
                return date;
        }

        // Fallback: let the runtime try common patterns
        if (DateOnly.TryParse(trimmed, out DateOnly fallback))
            return fallback;

        return null;
    }

    /// <summary>
    /// Converts a dollar-amount string (e.g. "1234.56" or "$1,234.56") to integer cents.
    /// Returns null if the value is blank or cannot be parsed.
    /// </summary>
    public static long? ParseDollarsToCents(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        string cleaned = value.Trim().TrimStart('$').Replace(",", "");
        if (decimal.TryParse(cleaned,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out decimal amount))
        {
            return (long)Math.Round(amount * 100, MidpointRounding.AwayFromZero);
        }

        return null;
    }
}
