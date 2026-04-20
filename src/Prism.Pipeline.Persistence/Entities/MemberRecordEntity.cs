namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Persisted canonical member record — one row per successfully mapped member.
/// Address is flattened into columns (no join needed for most queries).
/// </summary>
public sealed class MemberRecordEntity
{
    public int Id { get; set; }

    // FK to the run that produced this record
    public int RunLogId { get; set; }
    public PipelineRunLogEntity RunLog { get; set; } = null!;

    // ── Identity ──────────────────────────────────────────────────────────
    public required string MemberId { get; set; }
    public required string CreditUnionId { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? SsnLastFour { get; set; }

    // ── Contact ───────────────────────────────────────────────────────────
    public string? Email { get; set; }
    public string? Phone { get; set; }

    // ── Address (flattened owned type) ────────────────────────────────────
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? AddressCity { get; set; }
    public string? AddressState { get; set; }
    public string? AddressZipCode { get; set; }
    public string? AddressCountry { get; set; }

    // ── Account ───────────────────────────────────────────────────────────
    public string? AccountNumber { get; set; }

    /// <summary>Loan balance in cents (avoids floating-point).</summary>
    public long? LoanBalanceCents { get; set; }

    public DateOnly? EnrollmentDate { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
