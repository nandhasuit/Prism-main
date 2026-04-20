namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Tracks the end-to-end lifecycle of a single uploaded file through the pipeline.
/// One row per file. Updated by each stage listener as the batch progresses.
/// CorrelationId is the stable key across all 5 stages.
/// </summary>
public sealed class BatchJourneyEntity
{
    public int              Id                  { get; set; }
    public Guid             CorrelationId       { get; set; }   // unique — join key across all stages
    public Guid?            BatchId             { get; set; }   // set by Transform stage
    public string           CuId                { get; set; } = "";
    public string           BlobName            { get; set; } = "";
    public string           FinalStatus         { get; set; } = "InProgress";

    // Per-stage timestamps — null until that stage completes
    public DateTimeOffset   IngestedAt          { get; set; }
    public DateTimeOffset?  TransformedAt       { get; set; }
    public DateTimeOffset?  SchemaValidatedAt   { get; set; }
    public DateTimeOffset?  RulesValidatedAt    { get; set; }
    public DateTimeOffset?  PublishedAt         { get; set; }

    // Record counts
    public int?             RecordsIn           { get; set; }   // set by Transform
    public int?             RecordsDropped      { get; set; }   // set by RulesValidation
    public int?             RecordsOut          { get; set; }   // set by Publishing

    // Total wall-clock time from Ingest → Published
    public long?            TotalDurationMs     { get; set; }
}
