using Prism.Pipeline.AlphaCccu.Helpers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Mappers;

/// <summary>
/// Maps a DNA member row (from Members_Active or Members_Closed sheet) to
/// the canonical <see cref="CuMember"/>.
/// </summary>
public static class AlphaCccuMemberMapper
{
    public static CuMember Map(
        IReadOnlyDictionary<string, string> src,
        string cuId,
        string batchId,
        string sourceFileName)
    {
        string memberId = GetRequired(src, "MemberNumber");

        return new CuMember
        {
            CuId               = cuId,
            MemberId           = memberId,
            FirstName          = GetRequired(src, "FirstName"),
            LastName           = GetRequired(src, "LastName"),
            DateOfBirth        = DnaDateParser.Parse(GetRequired(src, "DateOfBirth")),
            Address            = NullIfEmpty(src, "Address1"),
            City               = NullIfEmpty(src, "City"),
            State              = NullIfEmpty(src, "State"),
            ZipCode            = NullIfEmpty(src, "PostalCode"),
            PhoneNumber        = PickPhone(src),
            Email              = NullIfEmpty(src, "EmailAddress"),
            MembershipOpenDate = DnaDateParser.ParseNullable(GetOrEmpty(src, "MemberSince")),
            MemberStatus       = MapStatus(src),
            CreditScore        = ParseIntNullable(GetOrEmpty(src, "CreditScore")),
            Income             = ParseDecimalNullable(GetOrEmpty(src, "AnnualIncome")),
            Employer           = NullIfEmpty(src, "Employer"),
            IngestionBatchId   = batchId,
            EffectiveDate      = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceSystemId     = memberId,
            SourceFileName     = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string GetRequired(IReadOnlyDictionary<string, string> row, string column)
    {
        if (!row.TryGetValue(column, out string? value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Required column '{column}' is missing or empty.");
        return value.Trim();
    }

    private static string GetOrEmpty(IReadOnlyDictionary<string, string> row, string column)
        => row.TryGetValue(column, out string? value) ? value ?? string.Empty : string.Empty;

    private static string? NullIfEmpty(IReadOnlyDictionary<string, string> row, string column)
    {
        string val = GetOrEmpty(row, column).Trim();
        return string.IsNullOrEmpty(val) ? null : val;
    }

    private static string? PickPhone(IReadOnlyDictionary<string, string> row)
    {
        foreach (string col in new[] { "CellPhone", "HomePhone", "WorkPhone" })
        {
            string val = GetOrEmpty(row, col).Trim();
            if (!string.IsNullOrEmpty(val))
                return val;
        }
        return null;
    }

    private static string MapStatus(IReadOnlyDictionary<string, string> row)
    {
        string closureReason = GetOrEmpty(row, "ClosureReason").Trim();
        if (string.Equals(closureReason, "Deceased Member", StringComparison.OrdinalIgnoreCase))
            return MemberStatus.Deceased;

        string status = GetOrEmpty(row, "MemberStatus").Trim();
        return status.ToUpperInvariant() switch
        {
            "ACTIVE" => MemberStatus.Active,
            "CLOSED" => MemberStatus.Closed,
            _        => MemberStatus.Active
        };
    }

    private static int? ParseIntNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return int.TryParse(value.Trim(), out int result) ? result : null;
    }

    private static decimal? ParseDecimalNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value.Trim(),
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out decimal result)
            ? result
            : null;
    }
}
