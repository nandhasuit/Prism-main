using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Validation;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class PublishingListenerTests
{
    private sealed class TestablePublishingListener : PublishingListener
    {
        public TestablePublishingListener(
            IKafkaConsumer<BusinessRuleValidationPassedEvent> consumer,
            IKafkaProducer<PublishCompletedEvent> producer,
            IKafkaProducer<BusinessRuleValidationPassedEvent> dlqProducer,
            ITopicNamingService topicNaming,
            IOptions<KafkaOptions> kafkaOptions,
            ILogger<PublishingListener> logger,
            ICanonicalRepository repository,
            IBlobStorageService blobService,
            IPipelineValidationService validationService,
            IPipelineValidationRepository validationRepo,
            IKafkaProducer<StageFailedEvent> stageFailedProducer,
            IKafkaMetricsRepository metrics,
            IPipelineTelemetryService telemetry,
            string cuId)
            : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger, repository, blobService, validationService, validationRepo, stageFailedProducer, metrics, telemetry, cuId)
        {
        }

        public string TestCuId => CuId;
        public string TestStageName => StageName;
        public string TestInputTopic => InputTopic;
        public string TestOutputTopic => OutputTopic;
        public string TestDlqTopic => DlqTopic;
    }

    private static TestablePublishingListener BuildListener(string cuId = "CU1")
    {
        Mock<IKafkaConsumer<BusinessRuleValidationPassedEvent>> consumer = new Mock<IKafkaConsumer<BusinessRuleValidationPassedEvent>>();
        Mock<IKafkaProducer<PublishCompletedEvent>> producer = new Mock<IKafkaProducer<PublishCompletedEvent>>();
        Mock<IKafkaProducer<BusinessRuleValidationPassedEvent>> dlqProducer = new Mock<IKafkaProducer<BusinessRuleValidationPassedEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();
        Mock<ICanonicalRepository> repository = new Mock<ICanonicalRepository>();
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IPipelineValidationService> validationService = new Mock<IPipelineValidationService>();
        Mock<IPipelineValidationRepository> validationRepo = new Mock<IPipelineValidationRepository>();
        Mock<IKafkaProducer<StageFailedEvent>> stageFailedProducer = new Mock<IKafkaProducer<StageFailedEvent>>();
        Mock<IKafkaMetricsRepository> metrics = new Mock<IKafkaMetricsRepository>();
        Mock<IPipelineTelemetryService> telemetry = new Mock<IPipelineTelemetryService>();

        topicNaming.Setup(t => t.PublishingTopic(cuId)).Returns($"{cuId.ToLower()}_publishing_listener");
        topicNaming.Setup(t => t.PublishingDlq(cuId)).Returns($"{cuId.ToLower()}_publishing_dlq");

        IOptions<KafkaOptions> kafkaOptions = Options.Create(new KafkaOptions
        {
            BootstrapServers = "localhost:9092",
            RetryAttempts = 1,
            RetryDelayMs = 10
        });

        return new TestablePublishingListener(
            consumer.Object,
            producer.Object,
            dlqProducer.Object,
            topicNaming.Object,
            kafkaOptions,
            NullLogger<PublishingListener>.Instance,
            repository.Object,
            blobService.Object,
            validationService.Object,
            validationRepo.Object,
            stageFailedProducer.Object,
            metrics.Object,
            telemetry.Object,
            cuId);
    }

    [Fact]
    public void CuId_ReturnsCuId()
    {
        // Arrange
        TestablePublishingListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestCuId.Should().Be("CU1");
    }

    [Fact]
    public void StageName_ReturnsPublishing()
    {
        // Arrange
        TestablePublishingListener listener = BuildListener();

        // Act / Assert
        listener.TestStageName.Should().Be("Publishing");
    }

    [Fact]
    public void InputTopic_ReturnsPublishingTopic()
    {
        // Arrange
        TestablePublishingListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestInputTopic.Should().Be("cu1_publishing_listener");
    }

    [Fact]
    public void OutputTopic_ReturnsNoopTopic()
    {
        // Arrange
        TestablePublishingListener listener = BuildListener("CU1");

        // Act / Assert
        // PublishingListener is the terminal stage and never produces output
        listener.TestOutputTopic.Should().Be("pipeline_noop");
    }

    [Fact]
    public void DlqTopic_ReturnsPublishingDlq()
    {
        // Arrange
        TestablePublishingListener listener = BuildListener("CU1");

        // Act / Assert
        listener.TestDlqTopic.Should().Be("cu1_publishing_dlq");
    }
}
