using System.Reflection;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka.Infrastructure;

/// <summary>
/// Kafka producer implementation that serializes <typeparamref name="TMessage"/> to JSON
/// and uses the message's <c>CuId</c> property as the Kafka partition key.
/// </summary>
/// <typeparam name="TMessage">The message type to produce.</typeparam>
public sealed class KafkaProducer<TMessage> : IKafkaProducer<TMessage>, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IProducer<string, string> producer;
    private readonly ILogger<KafkaProducer<TMessage>> logger;

    /// <summary>Initializes a new instance of <see cref="KafkaProducer{TMessage}"/>.</summary>
    public KafkaProducer(
        IOptions<KafkaOptions> options,
        ILogger<KafkaProducer<TMessage>> logger)
    {
        this.logger = logger;

        ProducerConfig config = new ProducerConfig
        {
            BootstrapServers = options.Value.BootstrapServers,
            Acks             = Acks.All,
            EnableIdempotence = true
        };

        this.producer = new ProducerBuilder<string, string>(config).Build();
    }

    /// <inheritdoc />
    public async Task ProduceAsync(string topic, TMessage message, CancellationToken ct = default)
    {
        string key   = ResolveKey(message);
        string value = JsonSerializer.Serialize(message, JsonOptions);

        Message<string, string> kafkaMessage = new Message<string, string> { Key = key, Value = value };

        DeliveryResult<string, string> result = await producer.ProduceAsync(topic, kafkaMessage, ct).ConfigureAwait(false);

        logger.LogDebug(
            "Produced {MessageType} to {Topic} [{Partition}@{Offset}] key={Key}",
            typeof(TMessage).Name, result.Topic, result.Partition.Value, result.Offset.Value, key);
    }

    /// <inheritdoc />
    public void Dispose() => producer.Dispose();

    /// <summary>
    /// Extracts the value of the <c>CuId</c> property from the message via reflection.
    /// Falls back to a new GUID string if the property is absent or returns null.
    /// </summary>
    private static string ResolveKey(TMessage message)
    {
        if (message is null)
            return Guid.NewGuid().ToString();

        PropertyInfo? prop = message.GetType().GetProperty("CuId");
        return prop?.GetValue(message)?.ToString() ?? Guid.NewGuid().ToString();
    }
}
