namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Snapshot of a Kafka consumer group's lag on a single topic-partition.
/// Lag = LatestOffset - CommittedOffset (messages waiting to be processed).
/// Collected every 60 seconds by <c>KafkaMetricsCollectorService</c>.
/// </summary>
public sealed class KafkaConsumerGroupLagEntity
{
    public int             Id               { get; set; }
    public DateTimeOffset  CollectedAt      { get; set; }
    public string          GroupId          { get; set; } = "";
    public string          GroupState       { get; set; } = "";
    public string          TopicName        { get; set; } = "";
    public int             PartitionId      { get; set; }
    public long            CommittedOffset  { get; set; }
    public long            LatestOffset     { get; set; }
    public long            Lag              { get; set; }
}
