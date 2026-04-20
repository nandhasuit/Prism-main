using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Validation;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class RulesValidationListenerTests
{
    private sealed class TestableRulesValidationListener : RulesValidationListener
    {
        public TestableRulesValidationListener(
            IKafkaConsumer<SchemaValidationPassedEvent> consumer,
            IKafkaProducer<BusinessRuleValidationPassedEvent> producer,
            IKafkaProducer<SchemaValidationPassedEvent> dlqProducer,
            ITopicNamingService topicNaming,
            IOptions<KafkaOptions> kafkaOptions,
            ILogger<RulesValidationListener> logger,
            IPipelineValidationService validationService,
            IKafkaProducer<StageFailedEvent> stageFailedProducer,
            IKafkaMetricsRepository metrics,
            IPipelineTelemetryService telemetry,
            string cuId)
            : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger, validationService, stageFailedProducer, metrics, telemetry, cuId)
        {
        }

        public string TestCuId => CuId;
        public string TestStageName => StageName;
        public string TestInputTopic => InputTopic;
        public string TestOutputTopic => OutputTopic;
        public string TestDlqTopic => DlqTopic;
    }

    private static TestableRulesValidationListener BuildListener(string cuId = "CU1")
    {
        Mock<IKafkaConsumer<SchemaValidationPassedEvent>> consumer = new Mock<IKafkaConsumer<SchemaValidationPassedEvent>>();
        Mock<IKafkaProducer<BusinessRuleValidationPassedEvent>> producer = new Mock<IKafkaProducer<BusinessRuleValidationPassedEvent>>();
        Mock<IKafkaProducer<SchemaValidationPassedEvent>> dlqProducer = new Mock<IKafkaProducer<SchemaValidationPassedEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();
        Mock<IPipelineValidationService> validationService = new Mock<IPipelineValidationService>();
        Mock<IKafkaProducer<StageFailedEvent>> stageFailedProducer = new Mock<IKafkaProducer<StageFailedEvent>>();
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        Mock<IPipelineTelemetryService> telemetry = new Mock<IPipelineTelemetryService>();

        topicNaming.Setup(t => t.RulesValidationTopic(cuId)).Returns($"{cuId.ToLower()}_rules_validation_listener");
        topicNaming.Setup(t => t.PublishingTopic(cuId)).Returns($"{cuId.ToLower()}_publishing_listener");
        topicNaming.Setup(t => t.RulesValidationDlq(cuId)).Returns($"{cuId.ToLower()}_rules_validation_dlq");

        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            RetryAttempts = 1,
            RetryDelayMs = 10
        });

        return new TestableRulesValidationListener(
            consumer.Object,
            producer.Object,
            dlqProducer.Object,
            topicNaming.Object,
            kafkaOptions,
            NullLogger<RulesValidationListener>.Instance,
            validationService.Object,
            stageFailedProducer.Object,
            metrics.Object,
            telemetry.Object,
            cuId);
    }

    [Fact]
    public void CuId_ReturnsCuId()
    {
        // Arrange
        TestableRulesValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestCuId.Should().Be("CU1");
    }

    [Fact]
    public void StageName_ReturnsRulesValidation()
    {
        // Arrange
        TestableRulesValidationListener listener = BuildListener();

        // Act / Assert
        listener.TestStageName.Should().Be("RulesValidation");
    }

    [Fact]
    public void InputTopic_ReturnsRulesValidationTopic()
    {
        // Arrange
        TestableRulesValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestInputTopic.Should().Be("cu1_rules_validation_listener");
    }

    [Fact]
    public void OutputTopic_ReturnsPublishingTopic()
    {
        // Arrange
        TestableRulesValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestOutputTopic.Should().Be("cu1_publishing_listener");
    }

    [Fact]
    public void DlqTopic_ReturnsRulesValidationDlq()
    {
        // Arrange
        TestableRulesValidationListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestDlqTopic.Should().Be("cu1_rules_validation_dlq");
    }
}
