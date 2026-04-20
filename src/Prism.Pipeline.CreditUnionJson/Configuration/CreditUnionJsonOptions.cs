namespace Prism.Pipeline.CreditUnionJson.Configuration;

public sealed class CreditUnionJsonOptions
{
    public static readonly string SectionName = "Pipelines:CreditUnionJson";

    /// <summary>
    /// When true, members that fail mapping are skipped rather than surfaced as errors.
    /// Default: false (surface all errors).
    /// </summary>
    public bool SkipRowsWithMappingErrors { get; set; } = false;
}
