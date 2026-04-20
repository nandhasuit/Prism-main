namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Current health state of one prism microservice pod in AKS.
/// One row per ServiceName — upserted every 60 s by ContainerTelemetryCollectorService.
/// Stored in container_telemetry.PodHealth.
/// </summary>
public sealed class ContainerPodHealthEntity
{
    public int              Id               { get; set; }
    public string           ServiceName      { get; set; } = string.Empty; // e.g. prism-ingestion
    public string           PodName          { get; set; } = string.Empty;
    public string           Namespace        { get; set; } = string.Empty;
    public string           PodPhase         { get; set; } = string.Empty; // Running/Pending/Failed/Succeeded
    public string?          ContainerState   { get; set; }                 // running/waiting/terminated
    public string?          ContainerReason  { get; set; }                 // e.g. CrashLoopBackOff
    public bool             IsReady          { get; set; }
    public int              RestartCount     { get; set; }
    public string?          NodeName         { get; set; }
    public string?          PodIp            { get; set; }
    public DateTimeOffset?  PodStartTime     { get; set; }
    public DateTimeOffset   CollectedAt      { get; set; }
}
