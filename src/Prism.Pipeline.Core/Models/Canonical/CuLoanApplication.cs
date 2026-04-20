namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>cfl.CU_LoanApplications</c>.
/// Loan origination workflow data. Soft-linked to CuLoan via
/// MemberId + FundingDate ≈ OriginationDate (no hard FK).
/// Load strategy: UPSERT by (CuId, LoanApplicationId).
/// </summary>
public sealed record CuLoanApplication
{
    // ── Keys ─────────────────────────────────────────────────────────────────
    public required string CuId { get; init; }
    public required string LoanApplicationId { get; init; }
    public required string MemberId { get; init; }

    // ── Application Details ───────────────────────────────────────────────────
    public required DateOnly ApplicationDate { get; init; }

    /// <summary>Auto | Mortgage | HELOC | PersonalUnsecured | CreditCard | StudentLoan | Other</summary>
    public required string LoanType { get; init; }

    /// <summary>Purchase | Refinance | CashOut | HomeImprovement | DebtConsolidation</summary>
    public string? LoanPurpose { get; init; }

    public required decimal RequestedAmount { get; init; }

    /// <summary>Branch | Online | Broker | MobileApp</summary>
    public string? ApplicationChannel { get; init; }

    // ── Underwriting Snapshot ─────────────────────────────────────────────────
    public int? CreditScore { get; init; }

    /// <summary>0.38 = 38% DTI. Range: 0–2.</summary>
    public decimal? DebtToIncomeRatio { get; init; }
    public decimal? CollateralValue { get; init; }

    // ── Workflow State ────────────────────────────────────────────────────────
    /// <summary>Intake | Underwriting | Approval | Closing | Funded</summary>
    public string? Stage { get; init; }

    /// <summary>Approved | Denied | Withdrawn | ConditionalApproval | Pending</summary>
    public string? DecisionOutcome { get; init; }

    public DateOnly? DecisionDate { get; init; }

    /// <summary>Soft link to CuLoan.OriginationDate.</summary>
    public DateOnly? FundingDate { get; init; }

    /// <summary>HMDA reportable origination fees.</summary>
    public decimal? Fees { get; init; }

    // ── Lineage ───────────────────────────────────────────────────────────────
    public required string IngestionBatchId { get; init; }
    public required DateOnly EffectiveDate { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;
    public string? SourceFileName { get; init; }
}

public static class ApplicationStage
{
    public static readonly string Intake       = "Intake";
    public static readonly string Underwriting = "Underwriting";
    public static readonly string Approval     = "Approval";
    public static readonly string Closing      = "Closing";
    public static readonly string Funded       = "Funded";
}

public static class DecisionOutcome
{
    public static readonly string Approved             = "Approved";
    public static readonly string Denied               = "Denied";
    public static readonly string Withdrawn            = "Withdrawn";
    public static readonly string ConditionalApproval  = "ConditionalApproval";
    public static readonly string Pending              = "Pending";
}
