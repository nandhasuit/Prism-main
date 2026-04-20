namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Current health state of one AKS node.
/// One row per NodeName — upserted every 60 s by ContainerTelemetryCollectorService.
/// Stored in container_telemetry.NodeHealth.
/// </summary>
public sealed class ContainerNodeHealthEntity
{
    public int            Id                  { get; set; }
    public string         NodeName            { get; set; } = string.Empty;
    public string?        KubernetesVersion   { get; set; }
    public string?        OsImage             { get; set; }
    public string         NodeStatus          { get; set; } = string.Empty; // Ready/NotReady
    public bool           IsReady             { get; set; }
    public DateTimeOffset CollectedAt         { get; set; }
}
