namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Kubernetes warning event from the prism namespace.
/// Deduplicated by ObjectName + Reason — upserted by ContainerTelemetryCollectorService.
/// Rows older than 7 days are purged on each collection cycle.
/// Stored in container_telemetry.ClusterEvents.
/// </summary>
public sealed class ContainerClusterEventEntity
{
    public long           Id           { get; set; }
    public string?        ServiceName  { get; set; }                 // owning prism service (may be null for node events)
    public string         ObjectKind   { get; set; } = string.Empty; // Pod/Node
    public string         ObjectName   { get; set; } = string.Empty;
    public string         Namespace    { get; set; } = string.Empty;
    public string         Reason       { get; set; } = string.Empty; // Unhealthy / OOMKilling / FailedScheduling …
    public string?        Message      { get; set; }
    public int            EventCount   { get; set; }
    public string         EventType    { get; set; } = string.Empty; // Warning/Normal
    public DateTimeOffset FirstSeen    { get; set; }
    public DateTimeOffset LastSeen     { get; set; }
    public DateTimeOffset CollectedAt  { get; set; }
}
