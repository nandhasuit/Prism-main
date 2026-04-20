namespace Prism.Pipeline.AlphaCccu.Configuration;

/// <summary>
/// Options for the Alpha CCCU (DNA Fiserv) canonical pipeline.
/// Bound from configuration section "Pipelines:AlphaCccu".
/// </summary>
public sealed class AlphaCccuOptions
{
    public static readonly string SectionName = "Pipelines:AlphaCccu";

    /// <summary>
    /// When true, records that fail mapping are silently skipped rather than surfaced as errors.
    /// Default: false (surface all errors).
    /// </summary>
    public bool SkipRowsWithMappingErrors { get; set; } = false;
}
