using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Listeners.Tests;

public sealed class BlobPollerServiceTests
{
    [Fact]
    public async Task ExecuteAsync_WhenBlobsFound_ProducesEventForEachBlob()
    {
        // Arrange
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IKafkaProducer<BlobDiscoveredEvent>> producer = new Mock<IKafkaProducer<BlobDiscoveredEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();

        blobService
            .Setup(b => b.ListBlobsAsync("CU1/", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "CU1/file1.json", "CU1/file2.json" });
        topicNaming
            .Setup(t => t.IngestionTopic("CU1"))
            .Returns("cu1_ingestion_listener");

        PipelineOptions options = new PipelineOptions
        {
            ActiveCuIds = new List<string> { "CU1" },
            PollIntervalMs = 100
        };
        IOptions<PipelineOptions> optionsWrapper = Options.Create(options);

        BlobPollerService service = new BlobPollerService(
            blobService.Object,
            producer.Object,
            topicNaming.Object,
            optionsWrapper,
            NullLogger<BlobPollerService>.Instance);

        // Act
        using CancellationTokenSource cts = new CancellationTokenSource();
        Task runTask = service.StartAsync(cts.Token);
        await Task.Delay(200);
        cts.Cancel();
        try { await runTask; } catch (OperationCanceledException) { }

        // Assert
        producer.Verify(
            p => p.ProduceAsync("cu1_ingestion_listener", It.IsAny<BlobDiscoveredEvent>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(2));
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoCuIds_ProducesNoEvents()
    {
        // Arrange
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IKafkaProducer<BlobDiscoveredEvent>> producer = new Mock<IKafkaProducer<BlobDiscoveredEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();

        PipelineOptions options = new PipelineOptions
        {
            ActiveCuIds = new List<string>(),
            PollIntervalMs = 100
        };
        IOptions<PipelineOptions> optionsWrapper = Options.Create(options);

        BlobPollerService service = new BlobPollerService(
            blobService.Object,
            producer.Object,
            topicNaming.Object,
            optionsWrapper,
            NullLogger<BlobPollerService>.Instance);

        // Act
        using CancellationTokenSource cts = new CancellationTokenSource();
        Task runTask = service.StartAsync(cts.Token);
        await Task.Delay(200);
        cts.Cancel();
        try { await runTask; } catch (OperationCanceledException) { }

        // Assert
        producer.Verify(
            p => p.ProduceAsync(It.IsAny<string>(), It.IsAny<BlobDiscoveredEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_WhenBlobListFails_ContinuesToOtherCus()
    {
        // Arrange
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IKafkaProducer<BlobDiscoveredEvent>> producer = new Mock<IKafkaProducer<BlobDiscoveredEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();

        blobService
            .Setup(b => b.ListBlobsAsync("CU1/", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Storage error"));
        blobService
            .Setup(b => b.ListBlobsAsync("CU2/", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "CU2/file.json" });
        topicNaming
            .Setup(t => t.IngestionTopic("CU2"))
            .Returns("cu2_ingestion_listener");

        PipelineOptions options = new PipelineOptions
        {
            ActiveCuIds = new List<string> { "CU1", "CU2" },
            PollIntervalMs = 100
        };
        IOptions<PipelineOptions> optionsWrapper = Options.Create(options);

        BlobPollerService service = new BlobPollerService(
            blobService.Object,
            producer.Object,
            topicNaming.Object,
            optionsWrapper,
            NullLogger<BlobPollerService>.Instance);

        // Act
        using CancellationTokenSource cts = new CancellationTokenSource();
        Task runTask = service.StartAsync(cts.Token);
        await Task.Delay(200);
        cts.Cancel();
        try { await runTask; } catch (OperationCanceledException) { }

        // Assert — CU2 was still processed despite CU1 failing
        producer.Verify(
            p => p.ProduceAsync("cu2_ingestion_listener", It.IsAny<BlobDiscoveredEvent>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(1));
    }

    [Fact]
    public async Task ExecuteAsync_BlobDiscoveredEvent_HasCorrectCuIdAndBlobUri()
    {
        // Arrange
        Mock<IBlobStorageService> blobService = new Mock<IBlobStorageService>();
        Mock<IKafkaProducer<BlobDiscoveredEvent>> producer = new Mock<IKafkaProducer<BlobDiscoveredEvent>>();
        Mock<ITopicNamingService> topicNaming = new Mock<ITopicNamingService>();

        blobService
            .Setup(b => b.ListBlobsAsync("CU1/", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "CU1/export-2026.json" });
        topicNaming
            .Setup(t => t.IngestionTopic("CU1"))
            .Returns("cu1_ingestion_listener");

        PipelineOptions options = new PipelineOptions
        {
            ActiveCuIds = new List<string> { "CU1" },
            PollIntervalMs = 100
        };
        IOptions<PipelineOptions> optionsWrapper = Options.Create(options);

        BlobDiscoveredEvent? capturedEvent = null;
        producer
            .Setup(p => p.ProduceAsync(It.IsAny<string>(), It.IsAny<BlobDiscoveredEvent>(), It.IsAny<CancellationToken>()))
            .Callback<string, BlobDiscoveredEvent, CancellationToken>((_, evt, _) => capturedEvent = evt)
            .Returns(Task.CompletedTask);

        BlobPollerService service = new BlobPollerService(
            blobService.Object,
            producer.Object,
            topicNaming.Object,
            optionsWrapper,
            NullLogger<BlobPollerService>.Instance);

        // Act
        using CancellationTokenSource cts = new CancellationTokenSource();
        Task runTask = service.StartAsync(cts.Token);
        await Task.Delay(200);
        cts.Cancel();
        try { await runTask; } catch (OperationCanceledException) { }

        // Assert
        capturedEvent.Should().NotBeNull();
        capturedEvent!.CuId.Should().Be("CU1");
        capturedEvent.BlobUri.Should().Be("CU1/export-2026.json");
    }
}
