using System.Security.Cryptography;
using System.Text;
using Prism.Pipeline.DELTA_CU.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.DELTA_CU.Mappers;

/// <summary>
/// Maps a <see cref="SymxchangeTransaction"/> to the canonical <see cref="CuTransaction"/>.
/// TransactionId is synthetic: SHA-256(DELTA_CU|accountId|postDatetime|amount|seqNo)[..24], lowercase.
/// </summary>
public static class DeltaCuTransactionMapper
{
    private const int TransactionIdLength = 24;

    public static CuTransaction Map(
        SymxchangeTransaction src,
        string cuId,
        string accountId,
        string memberId,
        int sequenceNo,
        string batchId,
        string sourceFileName)
    {
        DateTime postDatetime = ParsePostDateTime(src.TransactionPostDate);

        return new CuTransaction
        {
            CuId             = cuId,
            TransactionId    = BuildTransactionId(cuId, accountId, postDatetime, src.Amount, sequenceNo),
            AccountId        = accountId,
            MemberId         = memberId,
            TransactionDate  = DateTime.SpecifyKind(postDatetime, DateTimeKind.Utc),
            Amount           = src.Amount,
            TransactionType  = MapTransactionType(src.TransactionType),
            Description      = src.Comment,
            Channel          = MapChannel(src.DeviceType),
            BalanceAfter     = src.Balance,
            IsSyntheticKey   = true,
            IngestionBatchId = batchId,
            SourceFileName   = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string BuildTransactionId(
        string cuId,
        string accountId,
        DateTime postDatetime,
        decimal amount,
        int seqNo)
    {
        string raw = $"{cuId}|{accountId}|{postDatetime:yyyyMMddHHmmss}|{amount:F2}|{seqNo}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..TransactionIdLength].ToLowerInvariant();
    }

    private static string MapTransactionType(string typeCode) => typeCode switch
    {
        "LPY" => TransactionType.LoanPayment,
        "POS" => TransactionType.DebitCard,
        "DD"  => TransactionType.DirectDeposit,
        "ATM" => TransactionType.AtmWithdrawal,
        "XIN" => TransactionType.Transfer,
        "XFR" => TransactionType.Transfer,
        "CHK" => TransactionType.Check,
        "DEP" => TransactionType.Other,
        "WIR" => TransactionType.WireTransfer,
        "FEE" => TransactionType.Fee,
        "DIV" => TransactionType.Interest,
        _     => TransactionType.Other
    };

    private static string MapChannel(string? deviceType) => deviceType switch
    {
        "Online"  => TransactionChannel.Online,
        "ATM"     => TransactionChannel.Atm,
        "Branch"  => TransactionChannel.Branch,
        "Phone"   => TransactionChannel.Other,
        "Mobile"  => TransactionChannel.Mobile,
        _         => TransactionChannel.Other
    };

    private static DateTime ParsePostDateTime(string value)
    {
        if (DateTime.TryParse(value, out DateTime dt))
            return dt;

        throw new FormatException(
            $"Cannot parse TransactionPostDate '{value}' as a DateTime.");
    }
}
