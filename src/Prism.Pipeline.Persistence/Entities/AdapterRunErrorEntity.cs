namespace Prism.Pipeline.Persistence.Entities;

/// <summary>Row-level mapping error captured during a run.</summary>
public sealed class PipelineRunErrorEntity
{
    public int Id { get; set; }

    public int RunLogId { get; set; }
    public PipelineRunLogEntity RunLog { get; set; } = null!;

    public int RowIndex { get; set; }
    public string? FieldName { get; set; }
    public required string Message { get; set; }
    public required string Severity { get; set; }
    public string? RawValue { get; set; }
}
