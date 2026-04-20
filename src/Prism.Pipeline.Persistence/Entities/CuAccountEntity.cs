namespace Prism.Pipeline.Persistence.Entities;

public class CuAccountEntity
{
    public string CuId { get; set; } = default!;
    public string AccountId { get; set; } = default!;
    public string MemberId { get; set; } = default!;
    public string AccountType { get; set; } = default!;
    public DateOnly OpenDate { get; set; }
    public string AccountStatus { get; set; } = "Active";
    public decimal Balance { get; set; }
    public decimal? AvailableBalance { get; set; }
    public decimal? InterestRate { get; set; }
    public DateOnly? MaturityDate { get; set; }
    public bool IsSyntheticKey { get; set; }
    public string IngestionBatchId { get; set; } = default!;
    public DateOnly EffectiveDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? SourceFileName { get; set; }
}
