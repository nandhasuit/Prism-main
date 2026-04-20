namespace Prism.Pipeline.Listeners.Configuration;

/// <summary>
/// Pipeline-level configuration: which credit unions are active and how often to poll for new blobs.
/// Bind from the <c>Pipeline</c> section of appsettings or environment variables.
/// </summary>
public sealed class PipelineOptions
{
    /// <summary>The configuration section name used by <see cref="Microsoft.Extensions.Options"/>.</summary>
    public static readonly string SectionName = "Pipeline";

    /// <summary>Credit union IDs the poller should check on every poll cycle.</summary>
    public List<string> ActiveCuIds { get; init; } = new();

    /// <summary>Milliseconds between blob-listing sweeps across all active credit unions.</summary>
    public int PollIntervalMs { get; init; } = 30_000;

    /// <summary>
    /// Percentage of member-level transform errors above which a batch is aborted rather than partially saved.
    /// For example, <c>20.0</c> means abort if more than 20 % of members failed transformation.
    /// </summary>
    public double BatchAbortThresholdPercent { get; init; } = 20.0;
}
