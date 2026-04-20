using System.Globalization;
using Prism.Pipeline.CreditUnionJson.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.CreditUnionJson.Mappers;

/// <summary>
/// Maps a <see cref="KeystoneLoan"/> to the canonical <see cref="CuLoan"/>.
/// </summary>
public static class KeystoneLoanMapper
{
    private const string OriginationDateFormat = "MM/dd/yyyy";

    public static CuLoan Map(
        KeystoneLoan src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        return new CuLoan
        {
            CuId                    = cuId,
            LoanId                  = src.LoanId,
            MemberId                = memberId,
            LoanType                = MapLoanType(src.LoanType),
            LoanPurpose             = MapLoanPurpose(src.Purpose),
            OriginationDate         = ParseDate(src.OriginationDt, OriginationDateFormat),
            LoanAmount              = src.OriginalAmount,
            TermMonths              = src.TermMonths,
            LoanChannel             = MapChannel(src.Channel),
            CurrentBalance          = src.CurrentBalance,
            InterestRate            = src.Rate / 100m,   // source is 6.25 → store as 0.0625
            PaymentDueDate          = ParseFlexDate(src.NextPaymentDt),
            MonthlyPaymentAmount    = src.PaymentAmount,
            DelinquencyStatus       = MapDpdBucket(src.DpdBucket),
            DaysPastDue             = ParseDpd(src.DpdBucket),
            ChargeOffDate           = ParseFlexDate(src.ChargeOffDt),
            CollateralType          = MapCollateralType(src.Collateral?.Type),
            CollateralValue         = src.Collateral?.Value ?? src.Collateral?.AppraisalValue,
            CreditScoreAtOrigination = src.CreditScoreAtOrig,
            DebtToIncomeRatio       = src.DtiRatio,
            IngestionBatchId        = batchId,
            EffectiveDate           = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName          = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapLoanType(string loanType) => loanType.ToUpperInvariant() switch
    {
        "VH" => LoanType.Auto,
        "RE" => LoanType.Mortgage,
        "HE" => LoanType.Heloc,
        "PL" => LoanType.PersonalUnsecured,
        "CC" => LoanType.CreditCard,
        "SL" => LoanType.StudentLoan,
        _    => LoanType.Other
    };

    private static string? MapLoanPurpose(string? purpose) => purpose?.ToLowerInvariant() switch
    {
        "purchase"   => LoanPurpose.Purchase,
        "refi"       => LoanPurpose.Refinance,
        "cashout"    => LoanPurpose.CashOut,
        "debt_consol"=> LoanPurpose.DebtConsolidation,
        "home_imp"   => LoanPurpose.HomeImprovement,
        _            => purpose    // preserve unknown values as-is
    };

    private static string? MapChannel(string? channel) => channel?.ToLowerInvariant() switch
    {
        "branch" => "Branch",
        "online" => "Online",
        "broker" => "Broker",
        "mobile" => "MobileApp",
        _        => channel
    };

    private static string MapDpdBucket(string dpd) => dpd.ToUpperInvariant() switch
    {
        "0"  => DelinquencyStatus.Current,
        "30" => DelinquencyStatus.Delinquent30,
        "60" => DelinquencyStatus.Delinquent60,
        "90" => DelinquencyStatus.Delinquent90Plus,
        "CO" => DelinquencyStatus.ChargedOff,
        "PD" => DelinquencyStatus.Paid,
        _    => DelinquencyStatus.Current
    };

    private static int? ParseDpd(string dpd) => dpd.ToUpperInvariant() switch
    {
        "0"  => 0,
        "30" => 30,
        "60" => 60,
        "90" => 90,
        "CO" => null,
        _    => int.TryParse(dpd, out int n) ? n : null
    };

    private static string? MapCollateralType(string? type) => type?.ToLowerInvariant() switch
    {
        "vehicle"     => CollateralType.Auto,
        "real_estate" => CollateralType.RealEstate,
        null          => CollateralType.Unsecured,
        _             => CollateralType.Other
    };

    private static DateOnly ParseDate(string? value, string format)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            DateOnly.TryParseExact(value, format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateOnly result))
            return result;

        throw new FormatException($"Cannot parse origination date '{value}'.");
    }

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
