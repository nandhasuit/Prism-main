using System.Text.Json.Serialization;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.Core.Models;

/// <summary>
/// Result of a canonical pipeline run. Contains all mapped canonical entities
/// (members, accounts, loans, transactions, joint owners) plus any row-level errors.
/// </summary>
public sealed class CanonicalPipelineResult
{
    // ── Run metadata ──────────────────────────────────────────────────────────
    public string CreditUnionId { get; }
    public string SourceFilePath { get; }
    public DateTime ProcessedAt { get; }
    [JsonIgnore]
    public bool IsSuccess => Errors.Count == 0;

    // ── Canonical entities ────────────────────────────────────────────────────
    public IReadOnlyList<CuMember> Members { get; }
    public IReadOnlyList<CuAccount> Accounts { get; }
    public IReadOnlyList<CuLoan> Loans { get; }
    public IReadOnlyList<CuTransaction> Transactions { get; }
    public IReadOnlyList<CuJointOwner> JointOwners { get; }
    public IngestionBatch Batch { get; }
    public CuRegistry Registry { get; }

    // ── Errors ────────────────────────────────────────────────────────────────
    public IReadOnlyList<PipelineError> Errors { get; }

    [JsonConstructor]
    private CanonicalPipelineResult(
        string creditUnionId,
        string sourceFilePath,
        DateTime processedAt,
        IReadOnlyList<CuMember> members,
        IReadOnlyList<CuAccount> accounts,
        IReadOnlyList<CuLoan> loans,
        IReadOnlyList<CuTransaction> transactions,
        IReadOnlyList<CuJointOwner> jointOwners,
        IngestionBatch batch,
        CuRegistry registry,
        IReadOnlyList<PipelineError> errors)
    {
        CreditUnionId  = creditUnionId;
        SourceFilePath = sourceFilePath;
        ProcessedAt    = processedAt == default ? DateTime.UtcNow : processedAt;
        Members        = members;
        Accounts       = accounts;
        Loans          = loans;
        Transactions   = transactions;
        JointOwners    = jointOwners;
        Batch          = batch;
        Registry       = registry;
        Errors         = errors;
    }

    public static CanonicalPipelineResult Success(
        string creditUnionId,
        string sourceFilePath,
        IReadOnlyList<CuMember> members,
        IReadOnlyList<CuAccount> accounts,
        IReadOnlyList<CuLoan> loans,
        IReadOnlyList<CuTransaction> transactions,
        IReadOnlyList<CuJointOwner> jointOwners,
        IngestionBatch batch,
        CuRegistry registry)
        => new(creditUnionId, sourceFilePath, DateTime.UtcNow,
               members, accounts, loans, transactions, jointOwners,
               batch, registry, Array.Empty<PipelineError>());

    public static CanonicalPipelineResult Partial(
        string creditUnionId,
        string sourceFilePath,
        IReadOnlyList<CuMember> members,
        IReadOnlyList<CuAccount> accounts,
        IReadOnlyList<CuLoan> loans,
        IReadOnlyList<CuTransaction> transactions,
        IReadOnlyList<CuJointOwner> jointOwners,
        IngestionBatch batch,
        CuRegistry registry,
        IReadOnlyList<PipelineError> errors)
        => new(creditUnionId, sourceFilePath, DateTime.UtcNow,
               members, accounts, loans, transactions, jointOwners,
               batch, registry, errors);
}
