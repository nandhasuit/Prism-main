using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class TransformListenerTests
{
    private sealed class TestableTransformListener : TransformListener
    {
        public TestableTransformListener(
            IKafkaConsumer<BlobDownloadCompletedEvent> consumer,
            IKafkaProducer<TransformCompletedEvent> producer,
            IKafkaProducer<BlobDownloadCompletedEvent> dlqProducer,
            ITopicNamingService topicNaming,
            IOptions<KafkaOptions> kafkaOptions,
            ILogger<TransformListener> logger,
            ICanonicalPipeline pipeline,
            IOptions<PipelineOptions> pipelineOptions,
            IKafkaProducer<MemberTransformFailedEvent> memberFailedProducer,
            IKafkaProducer<BatchAbortedEvent> batchAbortedProducer,
            IKafkaProducer<StageFailedEvent> stageFailedProducer,
            IKafkaMetricsRepository metrics,
            IPipelineTelemetryService telemetry,
            string cuId)
            : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger, pipeline, pipelineOptions, memberFailedProducer, batchAbortedProducer, stageFailedProducer, metrics, telemetry, cuId)
        {
        }

        public string TestCuId => CuId;
        public string TestStageName => StageName;
        public string TestInputTopic => InputTopic;
        public string TestOutputTopic => OutputTopic;
        public string TestDlqTopic => DlqTopic;
    }

    private static TestableTransformListener BuildListener(string cuId = "CU1")
    {
        Mock<IKafkaConsumer<BlobDownloadCompletedEvent>> consumer = new Mock<IKafkaConsumer<BlobDownloadCompletedEvent>>();
        Mock<IKafkaProducer<TransformCompletedEvent>> producer = new Mock<IKafkaProducer<TransformCompletedEvent>>();
        Mock<IKafkaProducer<BlobDownloadCompletedEvent>> dlqProducer = new Mock<IKafkaProducer<BlobDownloadCompletedEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();
        Mock<ICanonicalPipeline> pipeline = new Mock<ICanonicalPipeline>();
        Mock<IKafkaProducer<MemberTransformFailedEvent>> memberFailedProducer = new Mock<IKafkaProducer<MemberTransformFailedEvent>>();
        Mock<IKafkaProducer<BatchAbortedEvent>> batchAbortedProducer = new Mock<IKafkaProducer<BatchAbortedEvent>>();
        Mock<IKafkaProducer<StageFailedEvent>> stageFailedProducer = new Mock<IKafkaProducer<StageFailedEvent>>();
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        Mock<IPipelineTelemetryService> telemetry = new Mock<IPipelineTelemetryService>();

        topicNaming.Setup(t => t.TransformTopic(cuId)).Returns($"{cuId.ToLower()}_transform_listener");
        topicNaming.Setup(t => t.SchemaValidationTopic(cuId)).Returns($"{cuId.ToLower()}_schema_validation_listener");
        topicNaming.Setup(t => t.TransformDlq(cuId)).Returns($"{cuId.ToLower()}_transform_dlq");

        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            RetryAttempts = 1
        });
        IOptions<PipelineOptions> pipelineOptions = Options.Create(new PipelineOptions
        {
            BatchAbortThresholdPercent = 20.0
        });

        return new TestableTransformListener(
            consumer.Object,
            producer.Object,
            dlqProducer.Object,
            topicNaming.Object,
            kafkaOptions,
            NullLogger<TransformListener>.Instance,
            pipeline.Object,
            pipelineOptions,
            memberFailedProducer.Object,
            batchAbortedProducer.Object,
            stageFailedProducer.Object,
            metrics.Object,
            telemetry.Object,
            cuId);
    }

    [Fact]
    public void CuId_ReturnsCuId()
    {
        // Arrange
        TestableTransformListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestCuId.Should().Be("CU1");
    }

    [Fact]
    public void StageName_ReturnsTransform()
    {
        // Arrange
        TestableTransformListener listener = BuildListener();

        // Act / Assert
        listener.TestStageName.Should().Be("Transform");
    }

    [Fact]
    public void InputTopic_ReturnsTransformTopic()
    {
        // Arrange
        TestableTransformListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestInputTopic.Should().Be("cu1_transform_listener");
    }

    [Fact]
    public void OutputTopic_ReturnsSchemaValidationTopic()
    {
        // Arrange
        TestableTransformListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestOutputTopic.Should().Be("cu1_schema_validation_listener");
    }

    [Fact]
    public void DlqTopic_ReturnsTransformDlq()
    {
        // Arrange
        TestableTransformListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestDlqTopic.Should().Be("cu1_transform_dlq");
    }
}
