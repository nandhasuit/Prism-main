using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Persists AKS container telemetry collected from the Kubernetes API.
/// Implemented as a singleton backed by <see cref="IDbContextFactory{PipelineDbContext}"/>
/// so it is safe to call from long-lived BackgroundService singletons.
/// </summary>
public interface IContainerTelemetryRepository
{
    /// <summary>Upserts current pod health — one row per ServiceName.</summary>
    Task UpsertPodHealthAsync(IReadOnlyList<ContainerPodHealthEntity> pods, CancellationToken ct = default);

    /// <summary>Upserts current node health — one row per NodeName.</summary>
    Task UpsertNodeHealthAsync(IReadOnlyList<ContainerNodeHealthEntity> nodes, CancellationToken ct = default);

    /// <summary>Appends point-in-time snapshots for uptime/restart trend queries.</summary>
    Task SaveHealthSnapshotsAsync(IReadOnlyList<ContainerHealthSnapshotEntity> snapshots, CancellationToken ct = default);

    /// <summary>
    /// Upserts K8s warning events, deduplicating by ObjectName + Reason.
    /// Also purges events older than 7 days.
    /// </summary>
    Task SaveClusterEventsAsync(IReadOnlyList<ContainerClusterEventEntity> events, CancellationToken ct = default);

    /// <summary>Deletes health snapshots older than <paramref name="retentionDays"/> days.</summary>
    Task PurgeOldSnapshotsAsync(int retentionDays = 7, CancellationToken ct = default);
}
