namespace Prism.Pipeline.Kafka.Configuration;

/// <summary>
/// Strongly-typed configuration for the Kafka infrastructure layer.
/// Bind from the <c>Kafka</c> section of appsettings or environment variables.
/// </summary>
public sealed class KafkaOptions
{
    /// <summary>The configuration section name used by <see cref="Microsoft.Extensions.Options"/>.</summary>
    public static readonly string SectionName = "Kafka";

    /// <summary>Comma-separated list of Kafka broker addresses (e.g. "localhost:9092").</summary>
    public string BootstrapServers { get; init; } = string.Empty;

    /// <summary>Prefix applied to all consumer group IDs to namespace them per environment.</summary>
    public string ConsumerGroupPrefix { get; init; } = "prism-pipeline";

    /// <summary>Number of times a failed produce or consume operation is retried before giving up.</summary>
    public int RetryAttempts { get; init; } = 3;

    /// <summary>Base delay in milliseconds between retry attempts.</summary>
    public int RetryDelayMs { get; init; } = 1000;

    /// <summary>Number of partitions to assign when provisioning new topics.</summary>
    public int TopicPartitions { get; init; } = 1;

    /// <summary>Replication factor to assign when provisioning new topics.</summary>
    public short TopicReplicationFactor { get; init; } = 1;

    /// <summary>Number of days messages are retained in provisioned topics before being deleted by Kafka.</summary>
    public int TopicRetentionDays { get; init; } = 7;
}
