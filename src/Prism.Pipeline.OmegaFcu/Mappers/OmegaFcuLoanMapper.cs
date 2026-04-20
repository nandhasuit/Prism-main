using Prism.Pipeline.OmegaFcu.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.OmegaFcu.Mappers;

/// <summary>
/// Maps an <see cref="OmegaLoan"/> to the canonical <see cref="CuLoan"/>.
/// LoanId is a synthetic key: OMEGA_FCU-{memberAccountNumber}-L{loan.Id}.
/// InterestRate source value is percentage (e.g. 20.47) — divided by 100 before storing.
/// </summary>
public static class OmegaFcuLoanMapper
{
    public static CuLoan Map(
        OmegaLoan src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        return new CuLoan
        {
            CuId                     = cuId,
            LoanId                   = $"{cuId}-{memberId}-L{src.Id}",
            MemberId                 = memberId,
            LoanType                 = MapLoanType(src.Type),
            LoanPurpose              = MapLoanPurpose(src.Purpose),
            OriginationDate          = DateOnly.Parse(src.OriginalDate),
            LoanAmount               = src.OriginalAmount,
            CurrentBalance           = src.Balance,
            InterestRate             = src.InterestRate / 100m,   // source is percentage — divide by 100
            TermMonths               = src.Term == 0 ? null : src.Term,
            PaymentDueDate           = ParseFlexDate(src.DueDate),
            MonthlyPaymentAmount     = src.PaymentDue,
            DelinquencyStatus        = MapDelinquencyStatus(src.DaysDelinquent),
            DaysPastDue              = src.DaysDelinquent,
            LoanChannel              = src.LoanChannel,
            CollateralType           = MapCollateralType(src.Collateral?.CollateralType),
            CollateralValue          = src.Collateral?.CollateralValue,
            CreditScoreAtOrigination = src.CreditScoreAtOrigination,
            DebtToIncomeRatio        = src.DebtToIncomeRatio,
            IngestionBatchId         = batchId,
            EffectiveDate            = DateOnly.FromDateTime(DateTime.UtcNow),
            SourceFileName           = sourceFileName
        };
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string MapLoanType(int type) => type switch
    {
        1 => LoanType.Auto,
        2 => LoanType.Mortgage,
        3 => LoanType.PersonalUnsecured,
        4 => LoanType.CreditCard,
        5 => LoanType.StudentLoan,
        6 => LoanType.Heloc,
        _ => LoanType.Other
    };

    private static string? MapLoanPurpose(string purpose) => purpose switch
    {
        "DebtConsolidation" => LoanPurpose.DebtConsolidation,
        "Refinance"         => LoanPurpose.Refinance,
        "CashOut"           => LoanPurpose.CashOut,
        "HomeImprovement"   => LoanPurpose.HomeImprovement,
        "Purchase"          => LoanPurpose.Purchase,
        _                   => null
    };

    private static string MapDelinquencyStatus(int daysDelinquent) => daysDelinquent switch
    {
        0          => DelinquencyStatus.Current,
        30         => DelinquencyStatus.Delinquent30,
        60         => DelinquencyStatus.Delinquent60,
        >= 90      => DelinquencyStatus.Delinquent90Plus,
        _          => DelinquencyStatus.Current
    };

    private static string? MapCollateralType(string? collateralType)
    {
        if (string.IsNullOrWhiteSpace(collateralType)) return null;
        return collateralType switch
        {
            "RealEstate" => CollateralType.RealEstate,
            "Vehicle"    => CollateralType.Other,
            _            => null
        };
    }

    private static DateOnly? ParseFlexDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
