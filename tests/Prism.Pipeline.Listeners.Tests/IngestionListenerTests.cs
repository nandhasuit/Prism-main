using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class IngestionListenerTests
{
    private sealed class TestableIngestionListener : IngestionListener
    {
        public TestableIngestionListener(
            IKafkaConsumer<BlobDiscoveredEvent> consumer,
            IKafkaProducer<BlobDownloadCompletedEvent> producer,
            IKafkaProducer<BlobDiscoveredEvent> dlqProducer,
            ITopicNamingService topicNaming,
            IOptions<KafkaOptions> kafkaOptions,
            ILogger<IngestionListener> logger,
            IBlobStorageService blobService,
            IKafkaProducer<StageFailedEvent> stageFailedProducer,
            IKafkaMetricsRepository metrics,
            IPipelineTelemetryService telemetry,
            string cuId)
            : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger, blobService, stageFailedProducer, metrics, telemetry, cuId)
        {
        }

        public string TestCuId => CuId;
        public string TestStageName => StageName;
        public string TestInputTopic => InputTopic;
        public string TestOutputTopic => OutputTopic;
        public string TestDlqTopic => DlqTopic;
    }

    private static TestableIngestionListener BuildListener(string cuId = "CU1")
    {
        Mock<IKafkaConsumer<BlobDiscoveredEvent>> consumer = new Mock<IKafkaConsumer<BlobDiscoveredEvent>>();
        Mock<IKafkaProducer<BlobDownloadCompletedEvent>> producer = new Mock<IKafkaProducer<BlobDownloadCompletedEvent>>();
        Mock<IKafkaProducer<BlobDiscoveredEvent>> dlqProducer = new Mock<IKafkaProducer<BlobDiscoveredEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IKafkaProducer<StageFailedEvent>> stageFailedProducer = new Mock<IKafkaProducer<StageFailedEvent>>();
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        Mock<IPipelineTelemetryService> telemetry = new Mock<IPipelineTelemetryService>();

        topicNaming.Setup(t => t.IngestionTopic(cuId)).Returns($"{cuId.ToLower()}_ingestion_listener");
        topicNaming.Setup(t => t.TransformTopic(cuId)).Returns($"{cuId.ToLower()}_transform_listener");
        topicNaming.Setup(t => t.IngestionDlq(cuId)).Returns($"{cuId.ToLower()}_ingestion_dlq");

        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            RetryAttempts = 1,
            RetryDelayMs = 10
        });

        return new TestableIngestionListener(
            consumer.Object,
            producer.Object,
            dlqProducer.Object,
            topicNaming.Object,
            kafkaOptions,
            NullLogger<IngestionListener>.Instance,
            blobService.Object,
            stageFailedProducer.Object,
            metrics.Object,
            telemetry.Object,
            cuId);
    }

    [Fact]
    public void CuId_ReturnsCuId()
    {
        // Arrange
        TestableIngestionListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestCuId.Should().Be("CU1");
    }

    [Fact]
    public void StageName_ReturnsIngestion()
    {
        // Arrange
        TestableIngestionListener listener = BuildListener();

        // Act / Assert
        listener.TestStageName.Should().Be("Ingestion");
    }

    [Fact]
    public void InputTopic_ReturnsIngestionTopic()
    {
        // Arrange
        TestableIngestionListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestInputTopic.Should().Be("cu1_ingestion_listener");
    }

    [Fact]
    public void OutputTopic_ReturnsTransformTopic()
    {
        // Arrange
        TestableIngestionListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestOutputTopic.Should().Be("cu1_transform_listener");
    }

    [Fact]
    public void DlqTopic_ReturnsIngestionDlq()
    {
        // Arrange
        TestableIngestionListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestDlqTopic.Should().Be("cu1_ingestion_dlq");
    }
}
