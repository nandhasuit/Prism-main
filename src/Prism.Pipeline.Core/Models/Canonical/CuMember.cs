namespace Prism.Pipeline.Core.Models.Canonical;

/// <summary>
/// Canonical model for <c>cfl.CU_Members</c>.
/// One row per member per CU. Composite PK: (CuId, MemberId).
/// Point-in-time snapshots tracked via EffectiveDate.
/// Load strategy: UPSERT by (CuId, MemberId) — latest snapshot wins.
/// </summary>
public sealed record CuMember
{
    // ── Keys ─────────────────────────────────────────────────────────────────
    public required string CuId { get; init; }
    public required string MemberId { get; init; }

    // ── Identity ─────────────────────────────────────────────────────────────
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required DateOnly DateOfBirth { get; init; }

    // ── Address ──────────────────────────────────────────────────────────────
    public string? Address { get; init; }
    public string? City { get; init; }

    /// <summary>Two-letter US state code.</summary>
    public string? State { get; init; }
    public string? ZipCode { get; init; }

    // ── Contact ──────────────────────────────────────────────────────────────
    public string? PhoneNumber { get; init; }
    public string? Email { get; init; }

    // ── Membership ───────────────────────────────────────────────────────────
    public DateOnly? MembershipOpenDate { get; init; }

    /// <summary>Active | Inactive | Deceased | Closed | Suspended</summary>
    public string MemberStatus { get; init; } = "Active";

    // ── Underwriting / Risk ───────────────────────────────────────────────────
    /// <summary>300–850 range enforced by CHECK constraint.</summary>
    public int? CreditScore { get; init; }
    public decimal? Income { get; init; }
    public string? Employer { get; init; }

    // ── Lineage & Audit ───────────────────────────────────────────────────────
    public required string IngestionBatchId { get; init; }
    public required DateOnly EffectiveDate { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; init; } = DateTime.UtcNow;

    // ── Source Traceability ───────────────────────────────────────────────────
    /// <summary>Raw ID from source before canonicalization.</summary>
    public string? SourceSystemId { get; init; }

    /// <summary>Which file this row came from.</summary>
    public string? SourceFileName { get; init; }
}

public static class MemberStatus
{
    public static readonly string Active    = "Active";
    public static readonly string Inactive  = "Inactive";
    public static readonly string Deceased  = "Deceased";
    public static readonly string Closed    = "Closed";
    public static readonly string Suspended = "Suspended";
}
