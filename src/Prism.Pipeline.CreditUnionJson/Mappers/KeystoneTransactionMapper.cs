using System.Security.Cryptography;
using System.Text;
using Prism.Pipeline.CreditUnionJson.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.CreditUnionJson.Mappers;

/// <summary>
/// Maps a <see cref="KeystoneTransaction"/> to the canonical <see cref="CuTransaction"/>.
/// TransactionId is synthetic: SHA-256(cuId|accountId|postedDate|amount|seqNo).
/// </summary>
public static class KeystoneTransactionMapper
{
    private static readonly int TransactionIdLength = 24;
    private static readonly string HashSeparator = "|";

    public static CuTransaction Map(
        KeystoneTransaction src,
        string cuId,
        string accountId,
        string memberId,
        int sequenceNo,
        string batchId,
        string sourceFileName)
    {
        DateOnly postedDate = ParsePostedDate(src.PostedDate);

        return new CuTransaction
        {
            CuId            = cuId,
            TransactionId   = BuildTransactionId(cuId, accountId, src.PostedDate, src.Amount, sequenceNo),
            AccountId       = accountId,
            MemberId        = memberId,
            TransactionDate = postedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Amount          = src.Amount,
            TransactionType = MapTranCode(src.TranCode, src.Amount),
            Description     = src.Description,
            BalanceAfter    = src.BalanceAfter,
            IsSyntheticKey  = true,
            IngestionBatchId = batchId,
            SourceFileName  = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Generates a deterministic SHA-256-based ID so the same transaction
    /// is never inserted twice across re-runs.
    /// </summary>
    private static string BuildTransactionId(
        string cuId, string accountId, string postedDate, decimal amount, int seqNo)
    {
        string raw = $"{cuId}{HashSeparator}{accountId}{HashSeparator}{postedDate}{HashSeparator}{amount:F2}{HashSeparator}{seqNo}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..TransactionIdLength];   // 24-char hex prefix
    }

    /// <summary>
    /// Maps Keystone tran_codes to canonical TransactionType.
    /// Codes < 3000 are credits; ≥ 3000 are debits.
    /// </summary>
    private static string MapTranCode(int tranCode, decimal amount) => tranCode switch
    {
        7001 => TransactionType.DirectDeposit,
        5001 => TransactionType.LoanPayment,
        3001 => TransactionType.DebitCard,
        6001 => TransactionType.AtmWithdrawal,
        6002 => TransactionType.AtmDeposit,
        2001 => TransactionType.Check,
        4001 => TransactionType.Transfer,
        4002 => TransactionType.Transfer,
        9001 => TransactionType.Fee,
        9002 => TransactionType.WireTransfer,
        1001 => TransactionType.Interest,
        8001 => TransactionType.MobileDeposit,
        _    => TransactionType.Other
    };

    private static DateOnly ParsePostedDate(string postedDate)
    {
        // Format: yyyyMMdd
        if (postedDate.Length == 8 &&
            int.TryParse(postedDate[..4], out int y) &&
            int.TryParse(postedDate[4..6], out int m) &&
            int.TryParse(postedDate[6..], out int d))
        {
            return new DateOnly(y, m, d);
        }

        throw new FormatException($"Cannot parse posted_date '{postedDate}' — expected yyyyMMdd.");
    }
}
