namespace Prism.Pipeline.Persistence.Entities;

public class CuLoanEntity
{
    public string CuId { get; set; } = default!;
    public string LoanId { get; set; } = default!;
    public string MemberId { get; set; } = default!;
    public string LoanType { get; set; } = default!;
    public string? LoanPurpose { get; set; }
    public DateOnly OriginationDate { get; set; }
    public decimal LoanAmount { get; set; }
    public int? TermMonths { get; set; }
    public string? LoanChannel { get; set; }
    public decimal CurrentBalance { get; set; }
    public decimal InterestRate { get; set; }
    public DateOnly? PaymentDueDate { get; set; }
    public decimal? MonthlyPaymentAmount { get; set; }
    public string DelinquencyStatus { get; set; } = "Current";
    public int? DaysPastDue { get; set; }
    public DateOnly? ChargeOffDate { get; set; }
    public string? CollateralType { get; set; }
    public decimal? CollateralValue { get; set; }
    public int? CreditScoreAtOrigination { get; set; }
    public decimal? DebtToIncomeRatio { get; set; }
    public string IngestionBatchId { get; set; } = default!;
    public DateOnly EffectiveDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? SourceFileName { get; set; }
}
