namespace Prism.Pipeline.Messaging.Interfaces;

/// <summary>
/// Abstraction over a Kafka producer for a specific message type.
/// Implementations are responsible for serializing <typeparamref name="TMessage"/>
/// and delivering it to the specified Kafka topic.
/// </summary>
/// <typeparam name="TMessage">The message type this producer handles.</typeparam>
public interface IKafkaProducer<TMessage>
{
    /// <summary>
    /// Serializes <paramref name="message"/> and produces it to the specified Kafka topic.
    /// Completes when the broker has acknowledged receipt.
    /// </summary>
    /// <param name="topic">The Kafka topic to produce the message to.</param>
    /// <param name="message">The message to serialize and produce.</param>
    /// <param name="ct">Token to observe for cancellation.</param>
    Task ProduceAsync(string topic, TMessage message, CancellationToken ct = default);
}
