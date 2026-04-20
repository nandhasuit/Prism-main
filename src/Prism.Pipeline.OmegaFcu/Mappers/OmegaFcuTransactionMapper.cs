using System.Security.Cryptography;
using System.Text;
using Prism.Pipeline.OmegaFcu.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.OmegaFcu.Mappers;

/// <summary>
/// Maps an <see cref="OmegaTransaction"/> to the canonical <see cref="CuTransaction"/>.
/// TransactionId is a synthetic SHA-256 hash: first 24 hex chars of
/// SHA-256(OMEGA_FCU|{accountId}|{postDate:yyyyMMdd}|{amount:F2}|{sequenceNumber}).
/// </summary>
public static class OmegaFcuTransactionMapper
{
    private const int TransactionIdLength = 24;

    public static CuTransaction Map(
        OmegaTransaction src,
        string cuId,
        string accountId,
        string memberId,
        int sequenceNo,
        string batchId,
        string sourceFileName)
    {
        DateTime postDate = DateTime.Parse(src.TransactionPostDate);

        return new CuTransaction
        {
            CuId             = cuId,
            TransactionId    = BuildTransactionId(cuId, accountId, postDate, src.Amount, sequenceNo),
            AccountId        = accountId,
            MemberId         = memberId,
            TransactionDate  = DateTime.SpecifyKind(postDate, DateTimeKind.Utc),
            Amount           = src.Amount,
            TransactionType  = MapTransactionType(src.TransactionType),
            Description      = src.Comment,
            Channel          = src.DeviceType,
            BalanceAfter     = src.Balance,
            IsSyntheticKey   = true,
            IngestionBatchId = batchId,
            SourceFileName   = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Deterministic SHA-256-based ID. Prevents duplicate inserts on pipeline re-runs.
    /// </summary>
    private static string BuildTransactionId(
        string cuId, string accountId, DateTime postDate, decimal amount, int sequenceNo)
    {
        string raw = $"{cuId}|{accountId}|{postDate:yyyyMMdd}|{amount:F2}|{sequenceNo}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..TransactionIdLength].ToLowerInvariant();
    }

    private static string MapTransactionType(string code) => code switch
    {
        "DD"  => TransactionType.DirectDeposit,
        "POS" => TransactionType.DebitCard,
        "ATM" => TransactionType.AtmWithdrawal,
        "DEP" => TransactionType.Other,
        "LPY" => TransactionType.LoanPayment,
        "XIN" => TransactionType.Transfer,
        "XFR" => TransactionType.Transfer,
        "WIR" => TransactionType.WireTransfer,
        "FEE" => TransactionType.Fee,
        "CHK" => TransactionType.Check,
        "DIV" => TransactionType.Interest,
        _     => TransactionType.Other
    };
}
