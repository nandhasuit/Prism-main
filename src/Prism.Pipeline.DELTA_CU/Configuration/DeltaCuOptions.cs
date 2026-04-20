namespace Prism.Pipeline.DELTA_CU.Configuration;

public sealed class DeltaCuOptions
{
    public static readonly string SectionName = "Pipelines:DELTA_CU";

    /// <summary>
    /// When true, members that fail mapping are silently skipped rather than surfaced as errors.
    /// Default: false (surface all errors).
    /// </summary>
    public bool SkipRowsWithMappingErrors { get; set; } = false;
}
