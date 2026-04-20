using Prism.Pipeline.Core.Models;

namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Entry-point contract for a Credit Union pipeline that maps source data to the
/// rich canonical schema (CuMember, CuLoan, CuAccount, CuTransaction, CuJointOwner).
/// Each credit union ships its own implementation in a dedicated project.
/// </summary>
public interface ICanonicalPipeline
{
    /// <summary>Unique identifier for this credit union (e.g. "CreditUnionJson").</summary>
    string CreditUnionId { get; }

    /// <summary>
    /// Processes a single file: reads it, maps all records to canonical models,
    /// and returns a result containing all canonical entities plus any row-level errors.
    /// </summary>
    Task<CanonicalPipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
