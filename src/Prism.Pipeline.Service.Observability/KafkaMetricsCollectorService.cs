using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners;

public sealed class KafkaMetricsCollectorService : BackgroundService
{
    private static readonly TimeSpan CollectionInterval = TimeSpan.FromSeconds(60);

    private readonly KafkaOptions               options;
    private readonly IReadOnlyList<string>      topics;
    private readonly IKafkaMetricsRepository    metrics;
    private readonly ILogger<KafkaMetricsCollectorService> logger;

    public KafkaMetricsCollectorService(
        IOptions<KafkaOptions>                 options,
        IEnumerable<string>                    topics,
        IKafkaMetricsRepository                metrics,
        ILogger<KafkaMetricsCollectorService>  logger)
    {
        this.options = options.Value;
        this.topics  = topics.ToList();
        this.metrics = metrics;
        this.logger  = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();

        logger.LogInformation(
            "[KafkaMetrics] Collector started — sampling {Count} topic(s) every {Interval}s",
            topics.Count, CollectionInterval.TotalSeconds);

        using PeriodicTimer timer = new PeriodicTimer(CollectionInterval);

        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
        {
            try
            {
                await CollectAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[KafkaMetrics] Collection cycle failed");
            }
        }
    }

    private async Task CollectAsync(CancellationToken ct)
    {
        DateTimeOffset collectedAt = DateTimeOffset.UtcNow;

        using IAdminClient adminClient = new AdminClientBuilder(
            new AdminClientConfig { BootstrapServers = options.BootstrapServers })
            .Build();

        List<KafkaTopicOffsetEntity> offsetRows = [];

        foreach (string topic in topics)
        {
            try
            {
                Metadata meta = adminClient.GetMetadata(topic, TimeSpan.FromSeconds(10));
                TopicMetadata? topicMeta = meta.Topics.FirstOrDefault(t => t.Topic == topic);
                if (topicMeta is null) continue;

                List<TopicPartition> partitions = topicMeta.Partitions
                    .Select(p => new TopicPartition(topic, new Partition(p.PartitionId)))
                    .ToList();

                ListOffsetsResult earliestResult = await adminClient.ListOffsetsAsync(
                    partitions.Select(tp => new TopicPartitionOffsetSpec
                    {
                        TopicPartition = tp,
                        OffsetSpec     = OffsetSpec.Earliest(),
                    })).ConfigureAwait(false);

                ListOffsetsResult latestResult = await adminClient.ListOffsetsAsync(
                    partitions.Select(tp => new TopicPartitionOffsetSpec
                    {
                        TopicPartition = tp,
                        OffsetSpec     = OffsetSpec.Latest(),
                    })).ConfigureAwait(false);

                Dictionary<TopicPartition, long> earliestByTp = earliestResult.ResultInfos
                    .ToDictionary(
                        r => r.TopicPartitionOffsetError.TopicPartition,
                        r => r.TopicPartitionOffsetError.Offset.Value);

                Dictionary<TopicPartition, long> latestByTp = latestResult.ResultInfos
                    .ToDictionary(
                        r => r.TopicPartitionOffsetError.TopicPartition,
                        r => r.TopicPartitionOffsetError.Offset.Value);

                foreach (TopicPartition tp in partitions)
                {
                    offsetRows.Add(new KafkaTopicOffsetEntity
                    {
                        CollectedAt    = collectedAt,
                        TopicName      = topic,
                        PartitionId    = tp.Partition.Value,
                        EarliestOffset = earliestByTp.GetValueOrDefault(tp),
                        LatestOffset   = latestByTp.GetValueOrDefault(tp),
                    });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[KafkaMetrics] Could not query offsets for topic {Topic}", topic);
            }
        }

        if (offsetRows.Count > 0)
            await metrics.SaveTopicOffsetsAsync(offsetRows, ct).ConfigureAwait(false);

        List<KafkaConsumerGroupLagEntity> lagRows = [];

        try
        {
            List<GroupInfo> groups = adminClient.ListGroups(TimeSpan.FromSeconds(10));

            foreach (GroupInfo group in groups)
            {
                try
                {
                    List<ListConsumerGroupOffsetsResult> offsetResults = await adminClient.ListConsumerGroupOffsetsAsync(
                        new[] { new ConsumerGroupTopicPartitions(group.Group, null) }).ConfigureAwait(false);

                    List<TopicPartitionOffsetError> trackedTpos = offsetResults
                        .SelectMany(r => r.Partitions)
                        .Where(tpo => topics.Contains(tpo.TopicPartition.Topic))
                        .ToList();

                    if (trackedTpos.Count == 0) continue;

                    ListOffsetsResult latestResult = await adminClient.ListOffsetsAsync(
                        trackedTpos.Select(tpo => new TopicPartitionOffsetSpec
                        {
                            TopicPartition = tpo.TopicPartition,
                            OffsetSpec     = OffsetSpec.Latest(),
                        })).ConfigureAwait(false);

                    Dictionary<TopicPartition, long> latestByTp = latestResult.ResultInfos
                        .ToDictionary(
                            r => r.TopicPartitionOffsetError.TopicPartition,
                            r => r.TopicPartitionOffsetError.Offset.Value);

                    foreach (TopicPartitionOffsetError tpo in trackedTpos)
                    {
                        long committed = tpo.Offset.IsSpecial ? 0L : tpo.Offset.Value;
                        long latest    = latestByTp.GetValueOrDefault(tpo.TopicPartition);
                        long lag       = Math.Max(0, latest - committed);

                        lagRows.Add(new KafkaConsumerGroupLagEntity
                        {
                            CollectedAt     = collectedAt,
                            GroupId         = group.Group,
                            GroupState      = group.State.ToString(),
                            TopicName       = tpo.TopicPartition.Topic,
                            PartitionId     = tpo.TopicPartition.Partition.Value,
                            CommittedOffset = committed,
                            LatestOffset    = latest,
                            Lag             = lag,
                        });
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "[KafkaMetrics] Could not query lag for group {Group}", group.Group);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[KafkaMetrics] Could not list consumer groups");
        }

        if (lagRows.Count > 0)
            await metrics.SaveConsumerGroupLagsAsync(lagRows, ct).ConfigureAwait(false);

        logger.LogDebug(
            "[KafkaMetrics] Saved {Offsets} offset rows and {Lags} lag rows",
            offsetRows.Count, lagRows.Count);
    }
}
