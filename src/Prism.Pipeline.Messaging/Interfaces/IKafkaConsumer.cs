namespace Prism.Pipeline.Messaging.Interfaces;

/// <summary>
/// Wraps a deserialized Kafka message together with its routing metadata.
/// </summary>
/// <typeparam name="TMessage">The deserialized message type.</typeparam>
/// <param name="Value">The deserialized message payload.</param>
/// <param name="Topic">The Kafka topic the message was consumed from.</param>
/// <param name="Offset">The offset of the message within its partition.</param>
public sealed record KafkaMessage<TMessage>(TMessage Value, string Topic, long Offset);

/// <summary>
/// Abstraction over a Kafka consumer for a specific message type.
/// Callers must <see cref="Subscribe(string)"/> before calling <see cref="Consume"/>,
/// and must call <see cref="Commit"/> after each successful processing to advance the offset.
/// </summary>
/// <typeparam name="TMessage">The message type this consumer handles.</typeparam>
public interface IKafkaConsumer<TMessage> : IDisposable
{
    /// <summary>
    /// Subscribes the consumer to a single Kafka topic.
    /// Must be called before the first <see cref="Consume"/> call.
    /// </summary>
    /// <param name="topic">The Kafka topic to subscribe to.</param>
    void Subscribe(string topic);

    /// <summary>
    /// Subscribes the consumer to multiple Kafka topics simultaneously.
    /// Must be called before the first <see cref="Consume"/> call.
    /// </summary>
    /// <param name="topics">The Kafka topics to subscribe to.</param>
    void Subscribe(IEnumerable<string> topics);

    /// <summary>
    /// Blocks until a message is available on the subscribed topic(s) or cancellation is requested,
    /// then returns the deserialized message together with its Kafka metadata.
    /// </summary>
    /// <param name="ct">Token to observe for cancellation.</param>
    /// <returns>A <see cref="KafkaMessage{TMessage}"/> containing the deserialized payload and routing metadata.</returns>
    KafkaMessage<TMessage> Consume(CancellationToken ct);

    /// <summary>
    /// Commits the current consumer position to the broker, signalling that the last
    /// consumed message has been successfully processed.
    /// Must be called after every successful <see cref="Consume"/> to prevent re-delivery.
    /// </summary>
    void Commit();
}
