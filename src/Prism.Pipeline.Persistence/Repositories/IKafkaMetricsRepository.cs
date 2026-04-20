using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Persists Kafka-derived observability data to Azure SQL.
/// Implemented as a singleton backed by <see cref="IDbContextFactory{PipelineDbContext}"/>
/// so it is safe to call from long-lived BackgroundService singletons.
/// </summary>
public interface IKafkaMetricsRepository
{
    /// <summary>Saves a batch of topic offset snapshots collected from AdminClient.</summary>
    Task SaveTopicOffsetsAsync(IReadOnlyList<KafkaTopicOffsetEntity> offsets, CancellationToken ct = default);

    /// <summary>Saves a batch of consumer group lag snapshots collected from AdminClient.</summary>
    Task SaveConsumerGroupLagsAsync(IReadOnlyList<KafkaConsumerGroupLagEntity> lags, CancellationToken ct = default);

    /// <summary>Records how long one pipeline stage took to process a single message.</summary>
    Task RecordStageTimingAsync(PipelineStageTimingEntity timing, CancellationToken ct = default);

    /// <summary>Persists a message that was routed to a Dead Letter Queue.</summary>
    Task SaveDlqEventAsync(DlqEventEntity dlqEvent, CancellationToken ct = default);

    /// <summary>
    /// Creates or updates the <see cref="BatchJourneyEntity"/> row for this CorrelationId.
    /// Only non-null fields in <paramref name="update"/> are applied.
    /// </summary>
    Task UpdateBatchJourneyAsync(BatchJourneyUpdate update, CancellationToken ct = default);
}

/// <summary>
/// Partial update payload for <see cref="IKafkaMetricsRepository.UpdateBatchJourneyAsync"/>.
/// Pass only the fields known at the current pipeline stage; nulls are ignored.
/// </summary>
public sealed record BatchJourneyUpdate(
    Guid             CorrelationId,
    string?          CuId                = null,
    string?          BlobName            = null,
    Guid?            BatchId             = null,
    int?             RecordsIn           = null,
    int?             RecordsDropped      = null,
    int?             RecordsOut          = null,
    DateTimeOffset?  IngestedAt          = null,
    DateTimeOffset?  TransformedAt       = null,
    DateTimeOffset?  SchemaValidatedAt   = null,
    DateTimeOffset?  RulesValidatedAt    = null,
    DateTimeOffset?  PublishedAt         = null,
    string?          FinalStatus         = null
);
