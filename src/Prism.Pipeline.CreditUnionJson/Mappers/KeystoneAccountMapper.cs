using Prism.Pipeline.CreditUnionJson.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.CreditUnionJson.Mappers;

/// <summary>
/// Maps a <see cref="KeystoneShare"/> to the canonical <see cref="CuAccount"/>.
/// AccountId is a synthetic key: {cuId}-{memberId}-{shareId}.
/// </summary>
public static class KeystoneAccountMapper
{
    public static CuAccount Map(
        KeystoneShare src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        return new CuAccount
        {
            CuId             = cuId,
            AccountId        = BuildAccountId(cuId, memberId, src.ShareId),
            MemberId         = memberId,
            AccountType      = MapShareType(src.ShareType),
            OpenDate         = ParseFlexDate(src.Opened) ?? DateOnly.MinValue,
            AccountStatus    = MapShareStatus(src.Status),
            Balance          = src.Balance,
            AvailableBalance = src.AvailableBalance,
            InterestRate     = src.DividendRate,
            MaturityDate     = ParseFlexDate(src.MaturityDt),
            IsSyntheticKey   = true,
            IngestionBatchId = batchId,
            EffectiveDate    = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName   = sourceFileName
        };
    }

    public static string BuildAccountId(string cuId, string memberId, string shareId)
        => $"{cuId}-{memberId}-{shareId}";

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapShareType(string shareType) => shareType.ToUpperInvariant() switch
    {
        "S0"   => AccountType.Share,
        "DFT"  => AccountType.DraftChecking,
        "IRA"  => AccountType.Ira,
        "MM"   => AccountType.MoneyMarket,
        "CERT" => AccountType.Certificate,
        "HSA"  => AccountType.Hsa,
        _      => AccountType.Other
    };

    private static string MapShareStatus(string status) => status.ToUpperInvariant() switch
    {
        "A" => AccountStatus.Active,
        "D" => AccountStatus.Dormant,
        "C" => AccountStatus.Closed,
        "F" => AccountStatus.Frozen,
        _   => AccountStatus.Active
    };

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
