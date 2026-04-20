using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Messaging.Tests;

public sealed class KafkaMessageTests
{
    [Fact]
    public void Constructor_SetsValue()
    {
        // Arrange
        string payload = "test-payload";

        // Act
        KafkaMessage<string> message = new(payload, "some-topic", 0L);

        // Assert
        message.Value.Should().Be(payload);
    }

    [Fact]
    public void Constructor_SetsTopic()
    {
        // Arrange
        string topic = "credituniona_ingestion_listener";

        // Act
        KafkaMessage<string> message = new("payload", topic, 0L);

        // Assert
        message.Topic.Should().Be(topic);
    }

    [Fact]
    public void Constructor_SetsOffset()
    {
        // Arrange
        long offset = 42L;

        // Act
        KafkaMessage<string> message = new("payload", "some-topic", offset);

        // Assert
        message.Offset.Should().Be(offset);
    }
}
