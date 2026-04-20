using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class SchemaValidationListenerTests
{
    private sealed class TestableSchemaValidationListener : SchemaValidationListener
    {
        public TestableSchemaValidationListener(
            IKafkaConsumer<TransformCompletedEvent> consumer,
            IKafkaProducer<SchemaValidationPassedEvent> producer,
            IKafkaProducer<TransformCompletedEvent> dlqProducer,
            ITopicNamingService topicNaming,
            IOptions<KafkaOptions> kafkaOptions,
            ILogger<SchemaValidationListener> logger,
            IKafkaProducer<SchemaValidationFailedEvent> failedProducer,
            IKafkaMetricsRepository metrics,
            IPipelineTelemetryService telemetry,
            string cuId)
            : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger, failedProducer, metrics, telemetry, cuId)
        {
        }

        public string TestCuId => CuId;
        public string TestStageName => StageName;
        public string TestInputTopic => InputTopic;
        public string TestOutputTopic => OutputTopic;
        public string TestDlqTopic => DlqTopic;
    }

    private static TestableSchemaValidationListener BuildListener(string cuId = "CU1")
    {
        Mock<IKafkaConsumer<TransformCompletedEvent>> consumer = new Mock<IKafkaConsumer<TransformCompletedEvent>>();
        Mock<IKafkaProducer<SchemaValidationPassedEvent>> producer = new Mock<IKafkaProducer<SchemaValidationPassedEvent>>();
        Mock<IKafkaProducer<TransformCompletedEvent>> dlqProducer = new Mock<IKafkaProducer<TransformCompletedEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();
        Mock<IKafkaProducer<SchemaValidationFailedEvent>> failedProducer = new Mock<IKafkaProducer<SchemaValidationFailedEvent>>();
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        Mock<IPipelineTelemetryService> telemetry = new Mock<IPipelineTelemetryService>();

        topicNaming.Setup(t => t.SchemaValidationTopic(cuId)).Returns($"{cuId.ToLower()}_schema_validation_listener");
        topicNaming.Setup(t => t.RulesValidationTopic(cuId)).Returns($"{cuId.ToLower()}_rules_validation_listener");
        topicNaming.Setup(t => t.SchemaValidationDlq(cuId)).Returns($"{cuId.ToLower()}_schema_validation_dlq");

        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            RetryAttempts = 1
        });

        return new TestableSchemaValidationListener(
            consumer.Object,
            producer.Object,
            dlqProducer.Object,
            topicNaming.Object,
            kafkaOptions,
            NullLogger<SchemaValidationListener>.Instance,
            failedProducer.Object,
            metrics.Object,
            telemetry.Object,
            cuId);
    }

    [Fact]
    public void CuId_ReturnsCuId()
    {
        // Arrange
        TestableSchemaValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestCuId.Should().Be("CU1");
    }

    [Fact]
    public void StageName_ReturnsSchemaValidation()
    {
        // Arrange
        TestableSchemaValidationListener listener = BuildListener();

        // Act / Assert
        listener.TestStageName.Should().Be("SchemaValidation");
    }

    [Fact]
    public void InputTopic_ReturnsSchemaValidationTopic()
    {
        // Arrange
        TestableSchemaValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestInputTopic.Should().Be("cu1_schema_validation_listener");
    }

    [Fact]
    public void OutputTopic_ReturnsRulesValidationTopic()
    {
        // Arrange
        TestableSchemaValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestOutputTopic.Should().Be("cu1_rules_validation_listener");
    }

    [Fact]
    public void DlqTopic_ReturnsSchemaValidationDlq()
    {
        // Arrange
        TestableSchemaValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestDlqTopic.Should().Be("cu1_schema_validation_dlq");
    }
}
