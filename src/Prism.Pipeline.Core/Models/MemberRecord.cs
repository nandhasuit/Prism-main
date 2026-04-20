namespace Prism.Pipeline.Core.Models;

/// <summary>
/// Flat canonical member record produced by a legacy (flat-file) pipeline.
/// Used by <see cref="Contracts.IPipeline"/> implementations (e.g. CCCU).
/// For the rich canonical schema, see <see cref="Canonical.CuMember"/>.
/// </summary>
public sealed class MemberRecord
{
    // ── Identity ──────────────────────────────────────────────────────────────
    public required string MemberId { get; init; }
    public required string CreditUnionId { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? SsnLastFour { get; init; }

    // ── Contact ───────────────────────────────────────────────────────────────
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public MemberAddress? Address { get; init; }

    // ── Account ───────────────────────────────────────────────────────────────
    public string? AccountNumber { get; init; }

    /// <summary>Loan balance stored in cents to avoid floating-point issues.</summary>
    public long? LoanBalanceCents { get; init; }

    public DateOnly? EnrollmentDate { get; init; }
    public DateTimeOffset ProcessedAt { get; init; } = DateTimeOffset.UtcNow;

    // ── Extensibility ─────────────────────────────────────────────────────────
    /// <summary>Pipeline-specific fields that don't fit the flat schema.</summary>
    public Dictionary<string, string> Metadata { get; init; } = new();
}

/// <summary>Mailing/physical address for a <see cref="MemberRecord"/>.</summary>
public sealed class MemberAddress
{
    public string? Line1 { get; init; }
    public string? Line2 { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? ZipCode { get; init; }
    public string? Country { get; init; }
}
