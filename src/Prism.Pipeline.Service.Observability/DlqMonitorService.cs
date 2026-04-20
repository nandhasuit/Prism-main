using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners;

public sealed class DlqMonitorService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOpts =
        new() { PropertyNameCaseInsensitive = true };

    private readonly KafkaOptions            options;
    private readonly IReadOnlyList<string>   dlqTopics;
    private readonly IKafkaMetricsRepository metrics;
    private readonly ILogger<DlqMonitorService> logger;

    public DlqMonitorService(
        IOptions<KafkaOptions>       options,
        IEnumerable<string>          dlqTopics,
        IKafkaMetricsRepository      metrics,
        ILogger<DlqMonitorService>   logger)
    {
        this.options   = options.Value;
        this.dlqTopics = dlqTopics.ToList();
        this.metrics   = metrics;
        this.logger    = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();

        if (dlqTopics.Count == 0)
        {
            logger.LogWarning("[DlqMonitor] No DLQ topics configured — monitor will not start");
            return;
        }

        logger.LogInformation("[DlqMonitor] Watching {Count} DLQ topic(s)", dlqTopics.Count);

        ConsumerConfig config = new ConsumerConfig
        {
            BootstrapServers = options.BootstrapServers,
            GroupId          = $"{options.ConsumerGroupPrefix}-dlq-monitor",
            AutoOffsetReset  = AutoOffsetReset.Latest,
            EnableAutoCommit = true,
        };

        using IConsumer<string, string> consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(dlqTopics);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                ConsumeResult<string, string> result = consumer.Consume(ct);
                if (result?.Message is null) continue;

                string payload   = result.Message.Value;
                string topicName = result.Topic;
                string stageName = TopicToStageName(topicName);

                string cuId          = "";
                Guid correlationId = Guid.Empty;

                try
                {
                    JsonDocument doc = JsonDocument.Parse(payload);
                    if (doc.RootElement.TryGetProperty("cuId", out JsonElement cuProp))
                        cuId = cuProp.GetString() ?? "";
                    if (doc.RootElement.TryGetProperty("correlationId", out JsonElement corrProp))
                        Guid.TryParse(corrProp.GetString(), out correlationId);
                }
                catch (Exception ex)
                {
                    logger.LogDebug(
                        ex,
                        "[DlqMonitor] Could not parse JSON payload from topic {Topic} — storing raw payload",
                        topicName);
                }

                await metrics.SaveDlqEventAsync(new DlqEventEntity
                {
                    TopicName     = topicName,
                    StageName     = stageName,
                    CuId          = cuId,
                    CorrelationId = correlationId,
                    Payload       = payload.Length > 8000 ? payload[..8000] : payload,
                    OccurredAt    = result.Message.Timestamp.UtcDateTime,
                }, ct).ConfigureAwait(false);

                logger.LogWarning(
                    "[DlqMonitor] DLQ event saved: Stage={Stage} CuId={CuId} CorrelationId={Corr}",
                    stageName, cuId, correlationId);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "[DlqMonitor] Error consuming DLQ message");
                await Task.Delay(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);
            }
        }

        consumer.Close();
    }

    private static string TopicToStageName(string topic)
    {
        if (topic.EndsWith("_ingestion_dlq",        StringComparison.OrdinalIgnoreCase)) return "Ingestion";
        if (topic.EndsWith("_transform_dlq",         StringComparison.OrdinalIgnoreCase)) return "Transform";
        if (topic.EndsWith("_schema_validation_dlq", StringComparison.OrdinalIgnoreCase)) return "SchemaValidation";
        if (topic.EndsWith("_rules_validation_dlq",  StringComparison.OrdinalIgnoreCase)) return "RulesValidation";
        if (topic.EndsWith("_publishing_dlq",        StringComparison.OrdinalIgnoreCase)) return "Publishing";
        return "Unknown";
    }
}
