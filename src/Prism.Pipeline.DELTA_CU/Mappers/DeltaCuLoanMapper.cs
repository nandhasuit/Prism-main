using Prism.Pipeline.DELTA_CU.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.DELTA_CU.Mappers;

/// <summary>
/// Maps a <see cref="SymxchangeLoan"/> to the canonical <see cref="CuLoan"/>.
/// LoanId is a synthetic key: DELTA_CU-{memberId}-{loan.Id}.
/// InterestRate source is percentage (e.g. 20.47) — divide by 100.
/// Term == 0 on CreditCard loans maps to null TermMonths.
/// </summary>
public static class DeltaCuLoanMapper
{
    public static CuLoan Map(
        SymxchangeLoan src,
        string cuId,
        string memberId,
        string batchId,
        string sourceFileName)
    {
        DateOnly originationDate = ParseDateOnly(src.OriginalDate)
            ?? throw new InvalidOperationException(
                $"Loan Id={src.Id} for member {memberId} has a missing or unparseable OriginalDate.");

        DateOnly? chargeOffDate  = ParseDateOnly(src.ChargeOffDate);
        DateOnly? dueDate        = ParseDateOnly(src.DueDate);

        return new CuLoan
        {
            CuId                     = cuId,
            LoanId                   = $"{cuId}-{memberId}-{src.Id}",
            MemberId                 = memberId,
            LoanType                 = MapLoanType(src.Type),
            LoanPurpose              = MapLoanPurpose(src.Purpose),
            OriginationDate          = originationDate,
            LoanAmount               = src.OriginalAmount,
            TermMonths               = src.Term == 0 ? null : src.Term,
            LoanChannel              = MapLoanChannel(src.LoanChannel),
            CurrentBalance           = src.Balance,
            InterestRate             = src.InterestRate / 100m,   // source is e.g. 20.47 → store 0.2047
            PaymentDueDate           = dueDate,
            MonthlyPaymentAmount     = src.PaymentDue,
            DelinquencyStatus        = DeriveDelinquencyStatus(src.DaysDelinquent, chargeOffDate, src.Balance),
            DaysPastDue              = src.DaysDelinquent,
            ChargeOffDate            = chargeOffDate,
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
        _ => LoanType.PersonalUnsecured
    };

    private static string? MapLoanPurpose(string? purpose) => purpose switch
    {
        "Purchase"          => LoanPurpose.Purchase,
        "Refinance"         => LoanPurpose.Refinance,
        "CashOut"           => LoanPurpose.CashOut,
        "HomeImprovement"   => LoanPurpose.HomeImprovement,
        "DebtConsolidation" => LoanPurpose.DebtConsolidation,
        _                   => null   // General, Education, Vacation, Medical, Other → null
    };

    private static string? MapLoanChannel(string? channel) => channel switch
    {
        "Branch"    => "Branch",
        "Online"    => "Online",
        "Broker"    => "Broker",
        "Phone"     => "Other",
        "MobileApp" => "MobileApp",
        _           => "Other"
    };

    private static string? MapCollateralType(string? collateralType) => collateralType switch
    {
        "RealEstate" => CollateralType.RealEstate,
        "Vehicle"    => CollateralType.Auto,
        null         => null,
        _            => null
    };

    private static string DeriveDelinquencyStatus(int daysDelinquent, DateOnly? chargeOffDate, decimal balance)
    {
        if (chargeOffDate.HasValue)
            return DelinquencyStatus.ChargedOff;

        if (balance == 0m && daysDelinquent == 0 && !chargeOffDate.HasValue)
            return DelinquencyStatus.Paid;

        return daysDelinquent switch
        {
            <= 29 => DelinquencyStatus.Current,
            <= 59 => DelinquencyStatus.Delinquent30,
            <= 89 => DelinquencyStatus.Delinquent60,
            _     => DelinquencyStatus.Delinquent90Plus
        };
    }

    private static DateOnly? ParseDateOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateOnly.TryParse(value, out DateOnly d)) return d;
        return null;
    }
}
