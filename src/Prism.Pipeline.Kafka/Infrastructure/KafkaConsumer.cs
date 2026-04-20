using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka.Infrastructure;

/// <summary>
/// Kafka consumer implementation that deserializes raw JSON messages into
/// <typeparamref name="TMessage"/> and exposes explicit offset commit control.
/// </summary>
/// <typeparam name="TMessage">The message type to consume.</typeparam>
public sealed class KafkaConsumer<TMessage> : IKafkaConsumer<TMessage>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IConsumer<string, string> consumer;
    private readonly ILogger logger;

    /// <summary>
    /// Initializes a new instance of <see cref="KafkaConsumer{TMessage}"/> with an explicit consumer group ID.
    /// </summary>
    /// <param name="options">Kafka connection and behaviour options.</param>
    /// <param name="consumerGroupId">The consumer group ID for this consumer instance.</param>
    /// <param name="logger">Logger for diagnostic output.</param>
    public KafkaConsumer(
        IOptions<KafkaOptions> options,
        string consumerGroupId,
        ILogger logger)
    {
        this.logger = logger;

        ConsumerConfig config = new ConsumerConfig
        {
            BootstrapServers = options.Value.BootstrapServers,
            GroupId          = consumerGroupId,
            AutoOffsetReset  = AutoOffsetReset.Earliest,

            // EnableAutoCommit = false is the ENTIRE recovery guarantee.
            // Kafka only marks a message as "done" when we explicitly call Commit().
            // If the server crashes before Commit(), Kafka re-delivers the message on restart.
            // This is how we resume from exactly where we left off after any crash.
            EnableAutoCommit = false,
        };

        this.consumer = new ConsumerBuilder<string, string>(config).Build();
    }

    /// <inheritdoc />
    public void Subscribe(string topic) => consumer.Subscribe(topic);

    /// <inheritdoc />
    public void Subscribe(IEnumerable<string> topics) => consumer.Subscribe(topics);

    /// <inheritdoc />
    public KafkaMessage<TMessage> Consume(CancellationToken ct)
    {
        ConsumeResult<string, string> result = consumer.Consume(ct);

        TMessage value = JsonSerializer.Deserialize<TMessage>(result.Message.Value, JsonOptions)
            ?? throw new InvalidOperationException(
                $"Deserialized null from Kafka message at {result.Topic}[{result.Partition}]@{result.Offset}.");

        logger.LogDebug(
            "Consumed {MessageType} from {Topic} [{Partition}@{Offset}]",
            typeof(TMessage).Name, result.Topic, result.Partition.Value, result.Offset.Value);

        return new KafkaMessage<TMessage>(value, result.Topic, result.Offset.Value);
    }

    /// <inheritdoc />
    public void Commit() => consumer.Commit();

    /// <inheritdoc />
    public void Dispose()
    {
        consumer.Close();
        consumer.Dispose();
    }
}
