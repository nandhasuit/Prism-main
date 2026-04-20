using Prism.Pipeline.OmegaFcu.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.OmegaFcu.Mappers;

/// <summary>
/// Maps an <see cref="OmegaShare"/> to the canonical <see cref="CuAccount"/>.
/// AccountId is a synthetic key: OMEGA_FCU-{memberAccountNumber}-{share.Id}.
/// </summary>
public static class OmegaFcuAccountMapper
{
    public static CuAccount Map(
        OmegaShare src,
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
            OpenDate         = DateOnly.Parse(src.OpenDate),
            AccountStatus    = src.Status,
            Balance          = src.Balance,
            AvailableBalance = src.AvailableBalance,
            InterestRate     = src.DividendRate,   // already decimal fraction — do NOT divide
            MaturityDate     = ParseFlexDate(src.MaturityDate),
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

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
