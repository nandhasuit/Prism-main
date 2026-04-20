namespace Prism.Pipeline.Persistence.Entities;

public class CuJointOwnerEntity
{
    public string CuId { get; set; } = default!;
    public string PrimaryMemberId { get; set; } = default!;
    public string JointMemberId { get; set; } = default!;
    public string AccountId { get; set; } = default!;
    public string? RelationshipType { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string IngestionBatchId { get; set; } = default!;
}
