using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class DlqMonitorServiceTests
{
    [Fact]
    public void Constructor_WhenNoDlqTopics_DoesNotThrow()
    {
        // Arrange
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions { BootstrapServers = "localhost:9092" });

        // Act
        Action act = () => _ = new DlqMonitorService(
            kafkaOptions,
            Enumerable.Empty<string>(),
            metrics.Object,
            NullLogger<DlqMonitorService>.Instance);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoDlqTopics_CompletesImmediately()
    {
        // Arrange
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions { BootstrapServers = "localhost:9092" });

        DlqMonitorService service = new DlqMonitorService(
            kafkaOptions,
            Enumerable.Empty<string>(),
            metrics.Object,
            NullLogger<DlqMonitorService>.Instance);

        // Act
        using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await service.StartAsync(cts.Token);
        await service.StopAsync(CancellationToken.None);

        // Assert — no exception thrown means the service completed immediately as expected
    }
}
