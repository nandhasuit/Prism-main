namespace Prism.Pipeline.Persistence.Entities;

public class IngestionBatchEntity
{
    public string IngestionBatchId { get; set; } = default!;
    public string CuId { get; set; } = default!;
    public string RunType { get; set; } = default!;
    public int? MappingVersion { get; set; }
    public string SourceFilePath { get; set; } = default!;
    public string? PipelineRunId { get; set; }
    public string Status { get; set; } = "Queued";
    public int? RowsRead { get; set; }
    public int? RowsLoaded { get; set; }
    public int? RowsFailed { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
