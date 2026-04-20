namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Snapshot of a Kafka topic partition's offset range at a point in time.
/// Collected every 60 seconds by <c>KafkaMetricsCollectorService</c>.
/// MessageCount = LatestOffset - EarliestOffset.
/// </summary>
public sealed class KafkaTopicOffsetEntity
{
    public int             Id              { get; set; }
    public DateTimeOffset  CollectedAt     { get; set; }
    public string          TopicName       { get; set; } = "";
    public int             PartitionId     { get; set; }
    public long            EarliestOffset  { get; set; }
    public long            LatestOffset    { get; set; }
}
