using Prism.Pipeline.Core.Models;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Persists the output of an pipeline run to the database.
/// </summary>
public interface IPipelineResultRepository
{
    /// <summary>
    /// Saves an <see cref="PipelineResult"/> (run log + member records + errors)
    /// as a single atomic transaction.
    /// </summary>
    Task SaveAsync(PipelineResult result, CancellationToken cancellationToken = default);
}
