namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Records how long a single pipeline stage took to process one message.
/// One row per stage per batch. Use CorrelationId to join across stages.
/// </summary>
public sealed class PipelineStageTimingEntity
{
    public int             Id              { get; set; }
    public Guid            CorrelationId   { get; set; }
    public string          CuId            { get; set; } = "";
    public string          StageName       { get; set; } = "";
    public DateTimeOffset  StartedAt       { get; set; }
    public DateTimeOffset  CompletedAt     { get; set; }
    public long            DurationMs      { get; set; }
}
