using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class KafkaMetricsCollectorServiceTests
{
    [Fact]
    public void Constructor_WithNoTopics_DoesNotThrow()
    {
        // Arrange
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092"
        });

        // Act
        Action act = () => _ = new KafkaMetricsCollectorService(
            kafkaOptions,
            Enumerable.Empty<string>(),
            metrics.Object,
            NullLogger<KafkaMetricsCollectorService>.Instance);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Constructor_WithTopics_DoesNotThrow()
    {
        // Arrange
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092"
        });

        // Act
        Action act = () => _ = new KafkaMetricsCollectorService(
            kafkaOptions,
            new[] { "cu1_ingestion_listener", "cu1_transform_listener" },
            metrics.Object,
            NullLogger<KafkaMetricsCollectorService>.Instance);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public async Task StartAsync_WithCancellation_StopsGracefully()
    {
        // Arrange
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092"
        });

        KafkaMetricsCollectorService service = new KafkaMetricsCollectorService(
            kafkaOptions,
            Enumerable.Empty<string>(),
            metrics.Object,
            NullLogger<KafkaMetricsCollectorService>.Instance);

        // Act — immediately cancel so the periodic loop never fires the AdminClient
        using CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();

        // StartAsync schedules ExecuteAsync but doesn't await the full execution
        await service.StartAsync(cts.Token);
        await service.StopAsync(CancellationToken.None);

        // Assert — no exception means graceful shutdown was handled
    }
}
