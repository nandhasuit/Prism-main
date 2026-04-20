using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Prism.Pipeline.AlphaCccu.Helpers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Mappers;

/// <summary>
/// Maps a DNA Transactions_MTD sheet row to the canonical <see cref="CuTransaction"/>.
/// TransactionId is always synthetic: SHA-256 of the natural composite key.
/// </summary>
public static class AlphaCccuTransactionMapper
{
    private const int TransactionIdLength = 24;

    public static CuTransaction Map(
        IReadOnlyDictionary<string, string> src,
        string cuId,
        string accountId,
        string memberId,
        int sequenceNo,
        string batchId,
        string sourceFileName)
    {
        string txDateRaw  = GetOrEmpty(src, "TransactionDate");
        string postedRaw  = GetOrEmpty(src, "PostedDate");
        string amountRaw  = GetRequired(src, "Amount");
        string tranCode   = GetOrEmpty(src, "TransactionCode").Trim();
        string checkNum   = GetOrEmpty(src, "CheckNumber").Trim();

        DateOnly txDate = string.IsNullOrWhiteSpace(txDateRaw)
            ? DnaDateParser.Parse(postedRaw)
            : DnaDateParser.Parse(txDateRaw);

        decimal amount    = decimal.Parse(amountRaw, NumberStyles.Number, CultureInfo.InvariantCulture);
        string  balRaw    = GetOrEmpty(src, "RunningBalance");
        decimal? balance  = ParseDecimalNullable(balRaw);

        return new CuTransaction
        {
            CuId             = cuId,
            TransactionId    = BuildTransactionId(cuId, accountId, txDate, amount, tranCode, checkNum),
            AccountId        = accountId,
            MemberId         = memberId,
            TransactionDate  = txDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            Amount           = amount,
            TransactionType  = MapTransactionType(tranCode),
            Description      = NullIfEmpty(src, "TransactionDescription"),
            Channel          = MapChannel(GetOrEmpty(src, "Channel")),
            BalanceAfter     = balance.HasValue ? Math.Round(balance.Value, 2) : null,
            IsSyntheticKey   = true,
            IngestionBatchId = batchId,
            SourceFileName   = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string BuildTransactionId(
        string cuId, string accountId, DateOnly txDate, decimal amount,
        string tranCode, string checkNumber)
    {
        string raw = $"{cuId}|{accountId}|{txDate:yyyyMMdd}|{amount:F2}|{tranCode}|{checkNumber}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash)[..TransactionIdLength].ToLowerInvariant();
    }

    private static string MapTransactionType(string tranCode) => tranCode.ToUpperInvariant() switch
    {
        "XIN" => TransactionType.Transfer,
        "XFR" => TransactionType.Transfer,
        "CHK" => TransactionType.Check,
        "ATM" => TransactionType.AtmWithdrawal,
        "DD"  => TransactionType.DirectDeposit,
        "DEP" => TransactionType.MobileDeposit,
        "DIV" => TransactionType.Interest,
        "FEE" => TransactionType.Fee,
        "POS" => TransactionType.DebitCard,
        "WIR" => TransactionType.WireTransfer,
        _     => TransactionType.Other
    };

    private static string? MapChannel(string channel)
    {
        if (string.IsNullOrWhiteSpace(channel)) return null;
        return channel.Trim() switch
        {
            "Teller" => TransactionChannel.Branch,
            "Mobile" => TransactionChannel.Mobile,
            "Online" => TransactionChannel.Online,
            "ATM"    => TransactionChannel.Atm,
            _        => null
        };
    }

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

    private static decimal? ParseDecimalNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal result)
            ? result
            : null;
    }
}
