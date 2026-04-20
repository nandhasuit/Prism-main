namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Point-in-time health snapshot for one prism service.
/// One row appended per service per 60 s collection cycle.
/// Used to compute uptime %, restart trend charts, and probe failure timelines.
/// Rows older than 7 days are purged on each collection cycle.
/// Stored in container_telemetry.HealthSnapshots.
/// </summary>
public sealed class ContainerHealthSnapshotEntity
{
    public long           Id           { get; set; }
    public string         ServiceName  { get; set; } = string.Empty;
    public bool           IsReady      { get; set; }
    public int            RestartCount { get; set; }
    public string         PodPhase     { get; set; } = string.Empty;
    public DateTimeOffset SnapshotTime { get; set; }
}
