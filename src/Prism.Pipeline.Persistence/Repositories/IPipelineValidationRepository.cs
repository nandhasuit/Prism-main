using Prism.Pipeline.Validation.Models;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Provides DB access for the pipeline validation gate workflow:
///   - Query prod counts after SaveAsync (used to build the Gate 3 prodSnapshot)
///   - Persist the completed PipelineValidationReport for audit and monitoring
/// </summary>
public interface IPipelineValidationRepository
{
    /// <summary>
    /// Queries the canonical DB for entity counts that were saved in a specific ingestion batch.
    /// Used to build the Gate 3 <see cref="DataSnapshot"/> (Prod stage).
    /// </summary>
    Task<DataSnapshot> QueryProdSnapshotAsync(
        string cuId,
        string ingestionBatchId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the completed three-gate validation report to the audit schema.
    /// </summary>
    Task SaveReportAsync(
        PipelineValidationReport report,
        CancellationToken cancellationToken = default);
}
