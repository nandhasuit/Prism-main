using Prism.Pipeline.DELTA_CU.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.DELTA_CU.Mappers;

/// <summary>
/// Maps a <see cref="SymxchangeShare"/> to the canonical <see cref="CuAccount"/>.
/// AccountId is a synthetic key: DELTA_CU-{memberId}-{share.Id}.
/// DividendRate is already a decimal fraction — do NOT divide by 100.
/// </summary>
public static class DeltaCuAccountMapper
{
    public static CuAccount Map(
        SymxchangeShare src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        return new CuAccount
        {
            CuId             = cuId,
            AccountId        = BuildAccountId(cuId, memberId, src.Id),
            MemberId         = memberId,
            AccountType      = MapShareCode(src.ShareCode),
            OpenDate         = ParseDateOnly(src.OpenDate) ?? DateOnly.MinValue,
            AccountStatus    = MapAccountStatus(src.Status),
            Balance          = src.Balance,
            AvailableBalance = src.AvailableBalance,
            InterestRate     = src.DividendRate,   // already decimal fraction, e.g. 0.0045
            MaturityDate     = ParseDateOnly(src.MaturityDate),
            IsSyntheticKey   = true,
            IngestionBatchId = batchId,
            EffectiveDate    = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName   = sourceFileName
        };
    }

    public static string BuildAccountId(string cuId, string memberId, int shareId)
        => $"{cuId}-{memberId}-{shareId}";

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapShareCode(int shareCode) => shareCode switch
    {
        0 => AccountType.Share,
        1 => AccountType.DraftChecking,
        2 => AccountType.MoneyMarket,
        3 => AccountType.Certificate,
        4 => AccountType.Ira,
        _ => AccountType.Other
    };

    private static string MapAccountStatus(string status) => status switch
    {
        "Active"  => AccountStatus.Active,
        "Dormant" => AccountStatus.Dormant,
        _         => AccountStatus.Active
    };

    private static DateOnly? ParseDateOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
