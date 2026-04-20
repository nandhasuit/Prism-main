using Prism.Pipeline.Kafka.Configuration;

namespace Prism.Pipeline.Kafka.Tests.Configuration;

public sealed class KafkaOptionsTests
{
    [Fact]
    public void SectionName_IsKafka()
    {
        // Arrange / Act / Assert
        KafkaOptions.SectionName.Should().Be("Kafka");
    }

    [Fact]
    public void BootstrapServers_DefaultIsEmpty()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.BootstrapServers.Should().Be(string.Empty);
    }

    [Fact]
    public void ConsumerGroupPrefix_DefaultIsTrustagePipeline()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.ConsumerGroupPrefix.Should().Be("prism-pipeline");
    }

    [Fact]
    public void RetryAttempts_DefaultIsThree()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.RetryAttempts.Should().Be(3);
    }

    [Fact]
    public void RetryDelayMs_DefaultIsOneThousand()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.RetryDelayMs.Should().Be(1000);
    }

    [Fact]
    public void TopicPartitions_DefaultIsOne()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.TopicPartitions.Should().Be(1);
    }

    [Fact]
    public void TopicReplicationFactor_DefaultIsOne()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.TopicReplicationFactor.Should().Be(1);
    }

    [Fact]
    public void TopicRetentionDays_DefaultIsSeven()
    {
        // Arrange
        KafkaOptions options = new();

        // Act / Assert
        options.TopicRetentionDays.Should().Be(7);
    }
}
