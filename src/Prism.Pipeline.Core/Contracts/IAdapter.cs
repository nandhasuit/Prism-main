using Prism.Pipeline.Core.Models;

namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Entry-point contract for a Credit Union pipeline.
/// Each credit union ships its own implementation in a dedicated NuGet package / repo.
/// </summary>
public interface IPipeline
{
    /// <summary>Unique identifier for this credit union (e.g. "CREDIT_UNION_A").</summary>
    string CreditUnionId { get; }

    /// <summary>
    /// Processes a single file: reads it, maps all records to canonical models,
    /// and returns a result containing the mapped records plus any validation errors.
    /// </summary>
    Task<PipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
