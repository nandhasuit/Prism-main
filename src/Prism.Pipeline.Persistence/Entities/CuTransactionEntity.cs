namespace Prism.Pipeline.Persistence.Entities;

public class CuTransactionEntity
{
    public string CuId { get; set; } = default!;
    public string TransactionId { get; set; } = default!;
    public string AccountId { get; set; } = default!;
    public string MemberId { get; set; } = default!;
    public DateTime TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public string TransactionType { get; set; } = default!;
    public string? Description { get; set; }
    public string? Channel { get; set; }
    public decimal? BalanceAfter { get; set; }
    public bool IsSyntheticKey { get; set; }
    public string IngestionBatchId { get; set; } = default!;
    public string? SourceFileName { get; set; }
}
