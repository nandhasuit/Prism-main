namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>cfl.CU_Registry</c>.
/// Master list of all onboarded Credit Unions. Every canonical table FKs back to this via CuId.
/// </summary>
public sealed record CuRegistry
{
    /// <summary>Business key e.g. 'CU_ALPHA'.</summary>
    public required string CuId { get; init; }

    public required string CuName { get; init; }

    /// <summary>Symitar, Corelation, DNA, Fiserv, etc.</summary>
    public string? CoreBankingSystem { get; init; }

    /// <summary>csv | json | fixed-width | xlsx | xml | zip</summary>
    public required string SourceFileFormat { get; init; }

    /// <summary>Groups CUs with similar schemas.</summary>
    public string? CohortId { get; init; }

    /// <summary>Azure Blob raw-zone prefix.</summary>
    public string? SourceBlobPath { get; init; }

    /// <summary>New | Onboarding | Active | Failed | Inactive</summary>
    public string OnboardingStatus { get; init; } = "New";

    /// <summary>Informational reference to MappingVersions.Version.</summary>
    public int? ActiveMappingVersion { get; init; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;

    public string? Notes { get; init; }
}

public static class OnboardingStatus
{
    public static readonly string New        = "New";
    public static readonly string Onboarding = "Onboarding";
    public static readonly string Active     = "Active";
    public static readonly string Failed     = "Failed";
    public static readonly string Inactive   = "Inactive";
}

public static class SourceFileFormat
{
    public static readonly string Csv        = "csv";
    public static readonly string Json       = "json";
    public static readonly string FixedWidth = "fixed-width";
    public static readonly string Xlsx       = "xlsx";
    public static readonly string Xml        = "xml";
    public static readonly string Zip        = "zip";
}
