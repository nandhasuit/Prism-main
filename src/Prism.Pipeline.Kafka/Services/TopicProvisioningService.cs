using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka.Services;

/// <summary>
/// Ensures all required Kafka topics exist for a set of credit unions.
/// Idempotent: topics that already exist are silently skipped.
/// </summary>
public sealed class TopicProvisioningService
{
    private readonly KafkaOptions options;
    private readonly ITopicNamingService naming;
    private readonly ILogger<TopicProvisioningService> logger;

    /// <summary>Initializes a new instance of <see cref="TopicProvisioningService"/>.</summary>
    public TopicProvisioningService(
        IOptions<KafkaOptions> options,
        ITopicNamingService naming,
        ILogger<TopicProvisioningService> logger)
    {
        this.options = options.Value;
        this.naming  = naming;
        this.logger  = logger;
    }

    /// <summary>
    /// Creates all 10 pipeline topics (5 main + 5 DLQ) for each of the supplied credit union IDs.
    /// Topics that already exist are logged at Information level and skipped without error.
    /// </summary>
    /// <param name="cuIds">Credit union identifiers for which topics should be provisioned.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    public async Task ProvisionAsync(IEnumerable<string> cuIds, CancellationToken ct = default)
    {
        long retentionMs = (long)options.TopicRetentionDays * 24 * 60 * 60 * 1000;

        using IAdminClient adminClient = new AdminClientBuilder(
            new AdminClientConfig { BootstrapServers = options.BootstrapServers })
            .Build();

        foreach (string cuId in cuIds)
        {
            string[] topicNames = new[]
            {
                naming.IngestionTopic(cuId),
                naming.TransformTopic(cuId),
                naming.SchemaValidationTopic(cuId),
                naming.RulesValidationTopic(cuId),
                naming.PublishingTopic(cuId),
                naming.IngestionDlq(cuId),
                naming.TransformDlq(cuId),
                naming.SchemaValidationDlq(cuId),
                naming.RulesValidationDlq(cuId),
                naming.PublishingDlq(cuId),
            };

            List<TopicSpecification> specs = topicNames.Select(name => new TopicSpecification
            {
                Name              = name,
                NumPartitions     = options.TopicPartitions,
                ReplicationFactor = options.TopicReplicationFactor,
                Configs           = new Dictionary<string, string>
                {
                    ["retention.ms"] = retentionMs.ToString()
                }
            }).ToList();

            try
            {
                await adminClient.CreateTopicsAsync(specs).ConfigureAwait(false);

                foreach (string name in topicNames)
                    logger.LogInformation("[{CuId}] Created Kafka topic: {Topic}", cuId, name);
            }
            catch (CreateTopicsException ex)
            {
                foreach (CreateTopicReport result in ex.Results)
                {
                    if (result.Error.Code == ErrorCode.TopicAlreadyExists)
                    {
                        logger.LogInformation(
                            "[{CuId}] Topic already exists, skipping: {Topic}", cuId, result.Topic);
                    }
                    else if (result.Error.IsError)
                    {
                        logger.LogError(
                            "[{CuId}] Failed to create topic {Topic}: {Reason}",
                            cuId, result.Topic, result.Error.Reason);
                        throw;
                    }
                }
            }
        }
    }
}
