namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>cfl.CU_JointOwners</c>.
/// Many-to-many bridge table. PrimaryMemberId is the account holder;
/// JointMemberId is the co-owner. Both reference CuMember.
/// Load strategy: FULL REPLACE per CU per batch (delete + insert).
/// </summary>
public sealed record CuJointOwner
{
    public required string CuId { get; init; }
    public required string PrimaryMemberId { get; init; }
    public required string JointMemberId { get; init; }
    public required string AccountId { get; init; }

    /// <summary>Spouse | Child | Parent | Sibling | Business | Other</summary>
    public string? RelationshipType { get; init; }

    public required DateOnly EffectiveDate { get; init; }
    public required string IngestionBatchId { get; init; }
}

public static class JointRelationshipType
{
    public static readonly string Spouse   = "Spouse";
    public static readonly string Child    = "Child";
    public static readonly string Parent   = "Parent";
    public static readonly string Sibling  = "Sibling";
    public static readonly string Business = "Business";
    public static readonly string Other    = "Other";
}
