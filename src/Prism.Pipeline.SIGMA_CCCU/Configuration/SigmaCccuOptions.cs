namespace Prism.Pipeline.SIGMA_CCCU.Configuration;

/// <summary>
/// Options for the Sigma Community Credit Union (DNA Fiserv) canonical pipeline.
/// Bound from configuration section "Pipelines:SIGMA_CCCU".
/// Reserved for future per-CU overrides (e.g. different sheet name, column alias).
/// </summary>
public sealed class SigmaCccuOptions
{
    public static readonly string SectionName = "Pipelines:SIGMA_CCCU";

    /// <summary>
    /// When true, records that fail mapping are silently skipped rather than surfaced as errors.
    /// Default: false (surface all errors).
    /// </summary>
    public bool SkipRowsWithMappingErrors { get; set; } = false;
}
