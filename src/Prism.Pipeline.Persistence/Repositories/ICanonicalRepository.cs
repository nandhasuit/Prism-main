using Prism.Pipeline.Core.Models;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Persists a <see cref="CanonicalPipelineResult"/> to the canonical Azure SQL schema.
/// </summary>
public interface ICanonicalRepository
{
    Task SaveAsync(CanonicalPipelineResult result, CancellationToken cancellationToken = default);
}
