using k8s;
using k8s.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Service.Observability;

/// <summary>
/// Background service that collects AKS container telemetry directly from the
/// Kubernetes API every 60 seconds and writes it to container_telemetry.* tables.
///
/// Data collected:
///   PodHealth        — current phase/ready/restart state per prism service
///   NodeHealth       — ready state per AKS node
///   HealthSnapshots  — point-in-time append for uptime % and restart trend charts
///   ClusterEvents    — Warning-type K8s events from the prism namespace
///
/// Authentication: uses in-cluster ServiceAccount token when running inside AKS.
/// Falls back to the local kubeconfig for local development.
///
/// Requires RBAC: Role with get/list/watch on pods, nodes, events
/// (see k8s/rbac-observability.yaml).
/// </summary>
public sealed class ContainerTelemetryCollectorService : BackgroundService
{
    private static readonly TimeSpan CollectionInterval = TimeSpan.FromSeconds(60);

    /// <summary>K8s namespace where all prism pods are deployed.</summary>
    private const string TrustageNamespace = "prism";

    /// <summary>Deployment names to track — matches the 7 AKS microservices.</summary>
    private static readonly HashSet<string> TrackedServices = new(StringComparer.OrdinalIgnoreCase)
    {
        "prism-webhook",
        "prism-ingestion",
        "prism-transform",
        "prism-schema-validation",
        "prism-rules-validation",
        "prism-publishing",
        "prism-observability",
    };

    private readonly IContainerTelemetryRepository repository;
    private readonly ILogger<ContainerTelemetryCollectorService> logger;

    public ContainerTelemetryCollectorService(
        IContainerTelemetryRepository repository,
        ILogger<ContainerTelemetryCollectorService> logger)
    {
        this.repository = repository;
        this.logger     = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();

        logger.LogInformation(
            "[ContainerTelemetry] Collector started — polling K8s API every {Interval}s",
            CollectionInterval.TotalSeconds);

        using PeriodicTimer timer = new PeriodicTimer(CollectionInterval);

        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
        {
            try
            {
                await CollectAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[ContainerTelemetry] Collection cycle failed");
            }
        }
    }

    // ── Collection ────────────────────────────────────────────────────────────

    private async Task CollectAsync(CancellationToken ct)
    {
        using IKubernetes client = BuildClient();
        DateTimeOffset collectedAt = DateTimeOffset.UtcNow;

        // ── 1. Pods ──────────────────────────────────────────────────────────
        V1PodList pods = await client.CoreV1
            .ListNamespacedPodAsync(TrustageNamespace, cancellationToken: ct)
            .ConfigureAwait(false);

        List<ContainerPodHealthEntity>      podRows      = [];
        List<ContainerHealthSnapshotEntity> snapshotRows = [];

        foreach (V1Pod pod in pods.Items)
        {
            string serviceName = ResolveServiceName(pod);
            if (!TrackedServices.Contains(serviceName)) continue;

            V1ContainerStatus? cs      = pod.Status?.ContainerStatuses?.FirstOrDefault();
            bool               isReady = cs?.Ready ?? false;
            int                restarts = cs?.RestartCount ?? 0;
            string             phase   = pod.Status?.Phase ?? "Unknown";

            podRows.Add(new ContainerPodHealthEntity
            {
                ServiceName     = serviceName,
                PodName         = pod.Metadata.Name,
                Namespace       = pod.Metadata.NamespaceProperty ?? TrustageNamespace,
                PodPhase        = phase,
                ContainerState  = GetContainerState(cs),
                ContainerReason = GetContainerReason(cs),
                IsReady         = isReady,
                RestartCount    = restarts,
                NodeName        = pod.Spec?.NodeName,
                PodIp           = pod.Status?.PodIP,
                PodStartTime    = pod.Status?.StartTime.HasValue == true
                    ? new DateTimeOffset(pod.Status.StartTime!.Value, TimeSpan.Zero)
                    : null,
                CollectedAt     = collectedAt,
            });

            snapshotRows.Add(new ContainerHealthSnapshotEntity
            {
                ServiceName  = serviceName,
                IsReady      = isReady,
                RestartCount = restarts,
                PodPhase     = phase,
                SnapshotTime = collectedAt,
            });
        }

        // ── 2. Nodes ─────────────────────────────────────────────────────────
        V1NodeList nodes = await client.CoreV1
            .ListNodeAsync(cancellationToken: ct)
            .ConfigureAwait(false);

        List<ContainerNodeHealthEntity> nodeRows = nodes.Items.Select(node =>
        {
            V1NodeCondition? readyCond = node.Status?.Conditions?
                .FirstOrDefault(c => c.Type == "Ready");
            bool isReady = readyCond?.Status == "True";

            return new ContainerNodeHealthEntity
            {
                NodeName          = node.Metadata.Name,
                KubernetesVersion = node.Status?.NodeInfo?.KubeletVersion,
                OsImage           = node.Status?.NodeInfo?.OsImage,
                NodeStatus        = isReady ? "Ready" : "NotReady",
                IsReady           = isReady,
                CollectedAt       = collectedAt,
            };
        }).ToList();

        // ── 3. Cluster events (Warning type) ─────────────────────────────────
        Corev1EventList events = await client.CoreV1
            .ListNamespacedEventAsync(
                TrustageNamespace,
                fieldSelector: "type=Warning",
                cancellationToken: ct)
            .ConfigureAwait(false);

        // Only events seen in the last 10 minutes to avoid old noise
        DateTimeOffset eventCutoff = collectedAt.AddMinutes(-10);

        List<ContainerClusterEventEntity> eventRows = events.Items
            .Where(e => e.LastTimestamp.HasValue && e.LastTimestamp.Value > eventCutoff)
            .Select(e => new ContainerClusterEventEntity
            {
                ServiceName = ResolveServiceNameFromObject(e.InvolvedObject?.Name),
                ObjectKind  = e.InvolvedObject?.Kind  ?? "Unknown",
                ObjectName  = e.InvolvedObject?.Name  ?? "",
                Namespace   = e.Metadata?.NamespaceProperty ?? TrustageNamespace,
                Reason      = e.Reason  ?? "",
                Message     = e.Message,
                EventCount  = e.Count.GetValueOrDefault(1),
                EventType   = e.Type    ?? "Warning",
                FirstSeen   = e.FirstTimestamp.HasValue
                    ? new DateTimeOffset(e.FirstTimestamp.Value, TimeSpan.Zero) : collectedAt,
                LastSeen    = e.LastTimestamp.HasValue
                    ? new DateTimeOffset(e.LastTimestamp.Value, TimeSpan.Zero) : collectedAt,
                CollectedAt = collectedAt,
            }).ToList();

        // ── Persist ───────────────────────────────────────────────────────────
        await repository.UpsertPodHealthAsync(podRows, ct).ConfigureAwait(false);
        await repository.SaveHealthSnapshotsAsync(snapshotRows, ct).ConfigureAwait(false);
        await repository.UpsertNodeHealthAsync(nodeRows, ct).ConfigureAwait(false);
        await repository.SaveClusterEventsAsync(eventRows, ct).ConfigureAwait(false);
        await repository.PurgeOldSnapshotsAsync(retentionDays: 7, ct).ConfigureAwait(false);

        logger.LogDebug(
            "[ContainerTelemetry] Saved {Pods} pods, {Nodes} nodes, {Events} events, {Snapshots} snapshots",
            podRows.Count, nodeRows.Count, eventRows.Count, snapshotRows.Count);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a Kubernetes client. Uses in-cluster config when running inside a pod,
    /// falls back to local kubeconfig for development.
    /// </summary>
    private static IKubernetes BuildClient()
    {
        KubernetesClientConfiguration config;
        try
        {
            config = KubernetesClientConfiguration.InClusterConfig();
        }
        catch
        {
            config = KubernetesClientConfiguration.BuildDefaultConfig();
        }
        return new Kubernetes(config);
    }

    /// <summary>
    /// Derives the deployment/service name from a pod's owner reference.
    /// ReplicaSet names look like "prism-ingestion-7d9f6b8c4" — we strip the trailing hash.
    /// </summary>
    private static string ResolveServiceName(V1Pod pod)
    {
        string? ownerName = pod.Metadata?.OwnerReferences?
            .FirstOrDefault(r => r.Kind is "ReplicaSet" or "Deployment" or "StatefulSet")
            ?.Name ?? pod.Metadata?.Name;

        return ownerName is null ? "unknown" : StripKubeHash(ownerName);
    }

    private static string? ResolveServiceNameFromObject(string? objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return null;
        string stripped = StripKubeHash(objectName);
        return TrackedServices.Contains(stripped) ? stripped : null;
    }

    /// <summary>
    /// Strips Kubernetes-generated hash suffixes from resource names.
    /// e.g. "prism-ingestion-7d9f6b8c4-xkp2m" → "prism-ingestion"
    /// </summary>
    private static string StripKubeHash(string name)
    {
        string[] parts = name.Split('-');
        int end = parts.Length;
        while (end > 1 && IsKubeHash(parts[end - 1]))
            end--;
        return string.Join('-', parts[0..end]);
    }

    /// <summary>
    /// Returns true only for genuine K8s-generated hash segments:
    ///   • 5-char pure-lowercase pod instance suffix  (e.g. "lckpz")
    ///   • 8-10 char alphanumeric ReplicaSet hash that contains at least one digit
    ///     (e.g. "5bb595f98b", "fd445c5b9")
    /// Pure-letter words like "ingestion" or "publishing" are NOT hashes.
    /// </summary>
    private static bool IsKubeHash(ReadOnlySpan<char> part) =>
        // Pod instance suffix: exactly 5 lowercase letters
        (part.Length == 5 &&
         System.MemoryExtensions.IndexOfAnyExceptInRange(part, 'a', 'z') == -1) ||
        // ReplicaSet / Deployment hash: 8-10 alphanumeric chars WITH at least one digit
        (part.Length >= 8 && part.Length <= 10 && IsAlphanumericLower(part) && HasDigit(part));

    private static bool IsAlphanumericLower(ReadOnlySpan<char> s)
    {
        foreach (char c in s)
            if (!char.IsAsciiLetterOrDigit(c)) return false;
        return true;
    }

    private static bool HasDigit(ReadOnlySpan<char> s)
    {
        foreach (char c in s)
            if (char.IsAsciiDigit(c)) return true;
        return false;
    }

    private static string? GetContainerState(V1ContainerStatus? cs)
    {
        if (cs is null) return null;
        if (cs.State?.Running    is not null) return "running";
        if (cs.State?.Waiting    is not null) return "waiting";
        if (cs.State?.Terminated is not null) return "terminated";
        return null;
    }

    private static string? GetContainerReason(V1ContainerStatus? cs) =>
        cs?.State?.Waiting?.Reason ?? cs?.State?.Terminated?.Reason;
}
