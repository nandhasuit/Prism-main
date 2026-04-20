using System.Globalization;
using Prism.Pipeline.AlphaCccu.Helpers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Mappers;

/// <summary>
/// Maps a DNA Deposits sheet row to the canonical <see cref="CuAccount"/>.
/// AccountId is taken verbatim from AccountNumber — IsSyntheticKey = false.
/// </summary>
public static class AlphaCccuAccountMapper
{
    public static CuAccount Map(
        IReadOnlyDictionary<string, string> src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        string accountId = GetRequired(src, "AccountNumber");

        return new CuAccount
        {
            CuId             = cuId,
            AccountId        = accountId,
            MemberId         = memberId,
            AccountType      = MapAccountType(GetRequired(src, "ProductCode")),
            OpenDate         = DnaDateParser.Parse(GetRequired(src, "OpenDate")),
            AccountStatus    = MapAccountStatus(GetRequired(src, "AccountStatus")),
            Balance          = Math.Round(
                                   decimal.Parse(GetRequired(src, "CurrentBalance"), NumberStyles.Number, CultureInfo.InvariantCulture),
                                   2),
            AvailableBalance = Math.Round(
                                   decimal.Parse(GetRequired(src, "AvailableBalance"), NumberStyles.Number, CultureInfo.InvariantCulture),
                                   2),
            InterestRate     = ParseDecimalNullable(GetOrEmpty(src, "DividendRate")),   // already a fraction — no conversion
            MaturityDate     = DnaDateParser.ParseNullable(GetOrEmpty(src, "MaturityDate")),
            IsSyntheticKey   = false,
            IngestionBatchId = batchId,
            EffectiveDate    = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName   = sourceFileName
        };
    }

    public static string BuildAccountId(string cuId, string memberId, string sourceAccountId)
        => $"{cuId}-{memberId}-{sourceAccountId}";

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapAccountType(string productCode) => productCode.ToUpperInvariant() switch
    {
        "SHR" => AccountType.Share,
        "DFT" => AccountType.DraftChecking,
        "MM"  => AccountType.MoneyMarket,
        "CD"  => AccountType.Certificate,
        "IRA" => AccountType.Ira,
        _     => AccountType.Other
    };

    private static string MapAccountStatus(string status) => status.ToUpperInvariant() switch
    {
        "ACTIVE"  => AccountStatus.Active,
        "DORMANT" => AccountStatus.Dormant,
        "CLOSED"  => AccountStatus.Closed,
        _         => AccountStatus.Active
    };

    private static string GetRequired(IReadOnlyDictionary<string, string> row, string column)
    {
        if (!row.TryGetValue(column, out string? value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Required column '{column}' is missing or empty.");
        return value.Trim();
    }

    private static string GetOrEmpty(IReadOnlyDictionary<string, string> row, string column)
        => row.TryGetValue(column, out string? value) ? value ?? string.Empty : string.Empty;

    private static decimal? ParseDecimalNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal result)
            ? result
            : null;
    }
}
