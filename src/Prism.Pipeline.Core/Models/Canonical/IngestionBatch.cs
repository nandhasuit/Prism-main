namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>audit.IngestionBatches</c>.
/// Tracks every pipeline execution. Written by the .NET Control Plane.
/// </summary>
public sealed record IngestionBatch
{
    public required string IngestionBatchId { get; init; }
    public required string CuId { get; init; }

    /// <summary>Onboarding | BAU</summary>
    public required string RunType { get; init; }

    public int? MappingVersion { get; init; }
    public required string SourceFilePath { get; init; }

    /// <summary>Databricks / ADF run ID.</summary>
    public string? PipelineRunId { get; init; }

    /// <summary>Queued | Running | Succeeded | Failed | Cancelled</summary>
    public string Status { get; init; } = "Queued";

    public int? RowsRead { get; init; }
    public int? RowsLoaded { get; init; }
    public int? RowsFailed { get; init; }
    public string? ErrorMessage { get; init; }

    public DateTime StartedAt { get; init; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; init; }

    /// <summary>Computed: seconds between StartedAt and CompletedAt.</summary>
    public int? DurationSeconds =>
        CompletedAt.HasValue
            ? (int)(CompletedAt.Value - StartedAt).TotalSeconds
            : null;
}

public static class BatchRunType
{
    public static readonly string Onboarding = "Onboarding";
    public static readonly string Bau        = "BAU";
}

public static class BatchStatus
{
    public static readonly string Queued    = "Queued";
    public static readonly string Running   = "Running";
    public static readonly string Succeeded = "Succeeded";
    public static readonly string Failed    = "Failed";
    public static readonly string Cancelled = "Cancelled";
}
