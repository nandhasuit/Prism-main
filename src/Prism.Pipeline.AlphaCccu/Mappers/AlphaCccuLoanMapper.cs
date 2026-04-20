using System.Globalization;
using Prism.Pipeline.AlphaCccu.Helpers;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.AlphaCccu.Mappers;

/// <summary>
/// Maps a DNA Loans_Current or Loans_Delinquent row to the canonical <see cref="CuLoan"/>.
/// Pass <paramref name="isDelinquent"/> = true for rows from the Loans_Delinquent sheet.
/// </summary>
public static class AlphaCccuLoanMapper
{
    public static CuLoan Map(
        IReadOnlyDictionary<string, string> src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName,
        bool isDelinquent)
    {
        string loanId      = GetRequired(src, "LoanNumber");
        string dpd         = GetOrEmpty(src, "DaysPastDue").Trim();
        int?   termMonths  = ParseTermMonths(GetOrEmpty(src, "TermMonths"));
        decimal? payment   = ParseDecimalNullable(GetOrEmpty(src, "PaymentAmount"));

        return new CuLoan
        {
            CuId                     = cuId,
            LoanId                   = loanId,
            MemberId                 = memberId,
            LoanType                 = MapLoanType(GetRequired(src, "LoanType")),
            LoanPurpose              = MapLoanPurpose(GetOrEmpty(src, "LoanPurpose")),
            OriginationDate          = DnaDateParser.Parse(GetRequired(src, "OriginationDate")),
            LoanAmount               = decimal.Parse(GetRequired(src, "OriginalAmount"), NumberStyles.Number, CultureInfo.InvariantCulture),
            CurrentBalance           = decimal.Parse(GetRequired(src, "CurrentBalance"), NumberStyles.Number, CultureInfo.InvariantCulture),
            InterestRate             = decimal.Parse(GetRequired(src, "InterestRate"), NumberStyles.Number, CultureInfo.InvariantCulture) / 100m,
            TermMonths               = termMonths,
            PaymentDueDate           = DnaDateParser.ParseNullable(GetOrEmpty(src, "NextPaymentDueDate")),
            MonthlyPaymentAmount     = (payment == 0m) ? null : payment,
            DaysPastDue              = ParseDpd(dpd, isDelinquent),
            DelinquencyStatus        = MapDelinquencyStatus(dpd, isDelinquent),
            CollateralType           = MapCollateralType(GetOrEmpty(src, "CollateralType")),
            CollateralValue          = ParseDecimalNullable(GetOrEmpty(src, "CollateralValue")),
            CreditScoreAtOrigination = ParseIntNullable(GetOrEmpty(src, "CreditScoreAtOrigination")),
            DebtToIncomeRatio        = ParseDecimalNullable(GetOrEmpty(src, "DebtToIncomeRatio")),
            LoanChannel              = MapLoanChannel(GetOrEmpty(src, "OriginationChannel")),
            IngestionBatchId         = batchId,
            EffectiveDate            = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName           = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapLoanType(string loanType) => loanType switch
    {
        "Auto"        => LoanType.Auto,
        "Mortgage"    => LoanType.Mortgage,
        "HomeEquity"  => LoanType.Heloc,
        "StudentLoan" => LoanType.StudentLoan,
        "Personal"    => LoanType.PersonalUnsecured,
        "CreditCard"  => LoanType.CreditCard,
        _             => LoanType.Other
    };

    private static string? MapLoanPurpose(string purpose) => purpose switch
    {
        "Purchase"           => LoanPurpose.Purchase,
        "Refinance"          => LoanPurpose.Refinance,
        "CashOut"            => LoanPurpose.CashOut,
        "HomeImprovement"    => LoanPurpose.HomeImprovement,
        "DebtConsolidation"  => LoanPurpose.DebtConsolidation,
        _                    => null
    };

    private static string? MapCollateralType(string collateral)
    {
        if (string.IsNullOrWhiteSpace(collateral)) return null;
        return collateral switch
        {
            "Vehicle"    => CollateralType.Auto,
            "RealEstate" => CollateralType.RealEstate,
            "Unsecured"  => CollateralType.Unsecured,
            _            => null
        };
    }

    private static string? MapLoanChannel(string channel)
    {
        if (string.IsNullOrWhiteSpace(channel)) return null;
        return channel switch
        {
            "Branch" => "Branch",
            "Online" => "Online",
            "Broker" => "Broker",
            "Phone"  => "Other",
            _        => null
        };
    }

    private static int? ParseDpd(string dpd, bool isDelinquent)
    {
        if (!isDelinquent)
            return int.TryParse(dpd, out int d) ? d : 0;

        return dpd switch
        {
            "90+" => 90,
            "60"  => 60,
            _     => int.TryParse(dpd, out int d) ? d : null
        };
    }

    private static string MapDelinquencyStatus(string dpd, bool isDelinquent)
    {
        if (!isDelinquent)
            return DelinquencyStatus.Current;

        return dpd switch
        {
            "90+" => DelinquencyStatus.Delinquent90Plus,
            "60"  => DelinquencyStatus.Delinquent60,
            _     => DelinquencyStatus.Current
        };
    }

    private static int? ParseTermMonths(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!int.TryParse(value.Trim(), out int months)) return null;
        return months == 0 ? null : months;    // 0 = revolving (credit cards)
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> row, string column)
    {
        if (!row.TryGetValue(column, out string? value) || string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Required column '{column}' is missing or empty.");
        return value.Trim();
    }

    private static string GetOrEmpty(IReadOnlyDictionary<string, string> row, string column)
        => row.TryGetValue(column, out string? value) ? value ?? string.Empty : string.Empty;

    private static int? ParseIntNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return int.TryParse(value.Trim(), out int result) ? result : null;
    }

    private static decimal? ParseDecimalNullable(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal result)
            ? result
            : null;
    }
}
