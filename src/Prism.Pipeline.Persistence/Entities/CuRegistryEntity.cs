namespace Prism.Pipeline.Persistence.Entities;

public class CuRegistryEntity
{
    public string CuId { get; set; } = default!;
    public string CuName { get; set; } = default!;
    public string? CoreBankingSystem { get; set; }
    public string SourceFileFormat { get; set; } = default!;
    public string? CohortId { get; set; }
    public string? SourceBlobPath { get; set; }
    public string OnboardingStatus { get; set; } = "Active";
    public int? ActiveMappingVersion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StateEnteredAt { get; set; }
    public string? Notes { get; set; }
}
