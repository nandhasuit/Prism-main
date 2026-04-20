namespace Prism.Pipeline.OmegaFcu.Configuration;

public sealed class OmegaFcuOptions
{
    public static readonly string SectionName = "Pipelines:OmegaFcu";

    /// <summary>
    /// When true, members that fail mapping are skipped rather than surfaced as errors.
    /// Default: false (surface all errors).
    /// </summary>
    public bool SkipRowsWithMappingErrors { get; set; } = false;
}
