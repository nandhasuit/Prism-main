namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Persisted record of a single file processing run.
/// One row per file processed by any pipeline.
/// </summary>
public sealed class PipelineRunLogEntity
{
    public int Id { get; set; }

    public required string CreditUnionId { get; set; }
    public required string SourceFilePath { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }

    public int TotalRows { get; set; }
    public int SuccessCount { get; set; }
    public int ErrorCount { get; set; }
    public bool IsSuccess { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Navigation properties
    public ICollection<MemberRecordEntity> MemberRecords { get; set; } = [];
    public ICollection<PipelineRunErrorEntity> Errors { get; set; } = [];
}
