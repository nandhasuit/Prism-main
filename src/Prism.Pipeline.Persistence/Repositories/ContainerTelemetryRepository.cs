using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Singleton implementation of <see cref="IContainerTelemetryRepository"/>.
/// Uses <see cref="IDbContextFactory{PipelineDbContext}"/> so each operation
/// opens its own short-lived DbContext — safe to call from singleton BackgroundServices.
/// </summary>
public sealed class ContainerTelemetryRepository : IContainerTelemetryRepository
{
    private readonly IDbContextFactory<PipelineDbContext> factory;

    public ContainerTelemetryRepository(IDbContextFactory<PipelineDbContext> factory)
        => this.factory = factory;

    /// <inheritdoc />
    public async Task UpsertPodHealthAsync(
        IReadOnlyList<ContainerPodHealthEntity> pods,
        CancellationToken ct = default)
    {
        if (pods.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);

        Dictionary<string, ContainerPodHealthEntity> existing = await db.ContainerPodHealth
            .ToDictionaryAsync(p => p.ServiceName, ct)
            .ConfigureAwait(false);

        // Multiple pods may share the same ServiceName (e.g. two replicas of prism-publishing).
        // Keep only the Ready pod, or the one with the most restarts if none are Ready.
        IEnumerable<ContainerPodHealthEntity> dedupedPods = pods
            .GroupBy(p => p.ServiceName)
            .Select(g => g.OrderByDescending(p => p.IsReady)
                          .ThenByDescending(p => p.RestartCount)
                          .First());

        foreach (ContainerPodHealthEntity pod in dedupedPods)
        {
            if (existing.TryGetValue(pod.ServiceName, out ContainerPodHealthEntity? row))
            {
                row.PodName         = pod.PodName;
                row.Namespace       = pod.Namespace;
                row.PodPhase        = pod.PodPhase;
                row.ContainerState  = pod.ContainerState;
                row.ContainerReason = pod.ContainerReason;
                row.IsReady         = pod.IsReady;
                row.RestartCount    = pod.RestartCount;
                row.NodeName        = pod.NodeName;
                row.PodIp           = pod.PodIp;
                row.PodStartTime    = pod.PodStartTime;
                row.CollectedAt     = pod.CollectedAt;
            }
            else
            {
                db.ContainerPodHealth.Add(pod);
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task UpsertNodeHealthAsync(
        IReadOnlyList<ContainerNodeHealthEntity> nodes,
        CancellationToken ct = default)
    {
        if (nodes.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);

        Dictionary<string, ContainerNodeHealthEntity> existing = await db.ContainerNodeHealth
            .ToDictionaryAsync(n => n.NodeName, ct)
            .ConfigureAwait(false);

        foreach (ContainerNodeHealthEntity node in nodes)
        {
            if (existing.TryGetValue(node.NodeName, out ContainerNodeHealthEntity? row))
            {
                row.KubernetesVersion = node.KubernetesVersion;
                row.OsImage           = node.OsImage;
                row.NodeStatus        = node.NodeStatus;
                row.IsReady           = node.IsReady;
                row.CollectedAt       = node.CollectedAt;
            }
            else
            {
                db.ContainerNodeHealth.Add(node);
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SaveHealthSnapshotsAsync(
        IReadOnlyList<ContainerHealthSnapshotEntity> snapshots,
        CancellationToken ct = default)
    {
        if (snapshots.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.ContainerHealthSnapshots.AddRange(snapshots);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SaveClusterEventsAsync(
        IReadOnlyList<ContainerClusterEventEntity> events,
        CancellationToken ct = default)
    {
        if (events.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);

        DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddDays(-7);

        // Load active events (last 7 days) keyed by dedup key.
        // Use GroupBy in case the DB already has duplicate keys from a prior bug.
        Dictionary<string, ContainerClusterEventEntity> existing = (await db.ContainerClusterEvents
            .Where(e => e.LastSeen >= cutoff)
            .ToListAsync(ct)
            .ConfigureAwait(false))
            .GroupBy(e => $"{e.ObjectName}|{e.Reason}")
            .ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.LastSeen).First());

        // Deduplicate incoming events — K8s may return multiple events for the
        // same object+reason; keep only the one with the latest LastSeen.
        IEnumerable<ContainerClusterEventEntity> deduped = events
            .GroupBy(e => $"{e.ObjectName}|{e.Reason}")
            .Select(g => g.OrderByDescending(e => e.LastSeen).First());

        foreach (ContainerClusterEventEntity evt in deduped)
        {
            string key = $"{evt.ObjectName}|{evt.Reason}";
            if (existing.TryGetValue(key, out ContainerClusterEventEntity? row))
            {
                row.EventCount  = evt.EventCount;
                row.LastSeen    = evt.LastSeen;
                row.CollectedAt = evt.CollectedAt;
                row.Message     = evt.Message;
            }
            else
            {
                db.ContainerClusterEvents.Add(evt);
            }
        }

        // Purge stale events
        await db.ContainerClusterEvents
            .Where(e => e.LastSeen < cutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task PurgeOldSnapshotsAsync(int retentionDays = 7, CancellationToken ct = default)
    {
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
        await db.ContainerHealthSnapshots
            .Where(s => s.SnapshotTime < cutoff)
            .ExecuteDeleteAsync(ct)
            .ConfigureAwait(false);
    }
}
