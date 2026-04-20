namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>cfl.CU_Loans</c>.
/// Core table for Prism insurance product eligibility, premium calculation,
/// and claims processing. Balance and status snapshot each BAU run.
/// Load strategy: UPSERT by (CuId, LoanId).
/// </summary>
public sealed record CuLoan
{
    // ── Keys ─────────────────────────────────────────────────────────────────
    public required string CuId { get; init; }
    public required string LoanId { get; init; }
    public required string MemberId { get; init; }

    // ── Loan Classification ───────────────────────────────────────────────────
    /// <summary>Auto | Mortgage | HELOC | PersonalUnsecured | CreditCard | StudentLoan | Other</summary>
    public required string LoanType { get; init; }

    /// <summary>Purchase | Refinance | CashOut | HomeImprovement | DebtConsolidation</summary>
    public string? LoanPurpose { get; init; }

    // ── Origination ───────────────────────────────────────────────────────────
    public required DateOnly OriginationDate { get; init; }

    /// <summary>Original principal.</summary>
    public required decimal LoanAmount { get; init; }

    /// <summary>NULL for revolving accounts (credit cards).</summary>
    public int? TermMonths { get; init; }

    /// <summary>Branch | Online | Broker | MobileApp</summary>
    public string? LoanChannel { get; init; }

    // ── Current State (updated every BAU run) ────────────────────────────────
    public required decimal CurrentBalance { get; init; }

    /// <summary>Current rate stored as decimal: 0.0625 = 6.25%.</summary>
    public required decimal InterestRate { get; init; }

    public DateOnly? PaymentDueDate { get; init; }
    public decimal? MonthlyPaymentAmount { get; init; }

    // ── Delinquency ───────────────────────────────────────────────────────────
    /// <summary>Current | Delinquent30 | Delinquent60 | Delinquent90Plus | ChargedOff | Paid</summary>
    public string DelinquencyStatus { get; init; } = "Current";

    public int? DaysPastDue { get; init; } = 0;
    public DateOnly? ChargeOffDate { get; init; }

    // ── Collateral ────────────────────────────────────────────────────────────
    /// <summary>Auto | RealEstate | Other | Unsecured</summary>
    public string? CollateralType { get; init; }
    public decimal? CollateralValue { get; init; }

    // ── Underwriting (at origination) ────────────────────────────────────────
    public int? CreditScoreAtOrigination { get; init; }

    /// <summary>0.38 = 38% DTI. Range: 0–2.</summary>
    public decimal? DebtToIncomeRatio { get; init; }

    // ── Lineage ───────────────────────────────────────────────────────────────
    public required string IngestionBatchId { get; init; }
    public required DateOnly EffectiveDate { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
    public string? SourceFileName { get; init; }
}

public static class LoanType
{
    public static readonly string Auto               = "Auto";
    public static readonly string Mortgage           = "Mortgage";
    public static readonly string Heloc              = "HELOC";
    public static readonly string PersonalUnsecured  = "PersonalUnsecured";
    public static readonly string CreditCard         = "CreditCard";
    public static readonly string StudentLoan        = "StudentLoan";
    public static readonly string Other              = "Other";
}

public static class LoanPurpose
{
    public static readonly string Purchase           = "Purchase";
    public static readonly string Refinance          = "Refinance";
    public static readonly string CashOut            = "CashOut";
    public static readonly string HomeImprovement    = "HomeImprovement";
    public static readonly string DebtConsolidation  = "DebtConsolidation";
}

public static class DelinquencyStatus
{
    public static readonly string Current           = "Current";
    public static readonly string Delinquent30      = "Delinquent30";
    public static readonly string Delinquent60      = "Delinquent60";
    public static readonly string Delinquent90Plus  = "Delinquent90Plus";
    public static readonly string ChargedOff        = "ChargedOff";
    public static readonly string Paid              = "Paid";
}

public static class CollateralType
{
    public static readonly string Auto        = "Auto";
    public static readonly string RealEstate  = "RealEstate";
    public static readonly string Unsecured   = "Unsecured";
    public static readonly string Other       = "Other";
}
