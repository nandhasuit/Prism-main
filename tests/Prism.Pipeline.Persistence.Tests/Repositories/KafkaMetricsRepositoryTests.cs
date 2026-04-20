using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Persistence.Tests.Repositories;

public sealed class KafkaMetricsRepositoryTests
{
    private static (KafkaMetricsRepository repo, PipelineDbContext db) CreateRepo()
    {
        DbContextOptions<PipelineDbContext> options = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        PipelineDbContext db = new PipelineDbContext(options);

        Mock<IDbContextFactory<PipelineDbContext>> factoryMock = new Mock<IDbContextFactory<PipelineDbContext>>();
        factoryMock
            .Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new PipelineDbContext(options));

        return (new KafkaMetricsRepository(factoryMock.Object), db);
    }

    [Fact]
    public async Task SaveTopicOffsetsAsync_EmptyList_SavesNothing()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        List<KafkaTopicOffsetEntity> offsets = new List<KafkaTopicOffsetEntity>();

        // Act
        await repo.SaveTopicOffsetsAsync(offsets, CancellationToken.None);

        // Assert
        int count = await db.KafkaTopicOffsets.CountAsync();
        count.Should().Be(0);
    }

    [Fact]
    public async Task SaveTopicOffsetsAsync_WithOffsets_SavesAllOffsets()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        List<KafkaTopicOffsetEntity> offsets = new List<KafkaTopicOffsetEntity>
        {
            new KafkaTopicOffsetEntity { CollectedAt = DateTimeOffset.UtcNow, TopicName = "test_topic", PartitionId = 0, EarliestOffset = 0, LatestOffset = 100 },
            new KafkaTopicOffsetEntity { CollectedAt = DateTimeOffset.UtcNow, TopicName = "test_topic", PartitionId = 1, EarliestOffset = 0, LatestOffset = 200 }
        };

        // Act
        await repo.SaveTopicOffsetsAsync(offsets, CancellationToken.None);

        // Assert
        int count = await db.KafkaTopicOffsets.CountAsync();
        count.Should().Be(2);
    }

    [Fact]
    public async Task SaveConsumerGroupLagsAsync_EmptyList_SavesNothing()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        List<KafkaConsumerGroupLagEntity> lags = new List<KafkaConsumerGroupLagEntity>();

        // Act
        await repo.SaveConsumerGroupLagsAsync(lags, CancellationToken.None);

        // Assert
        int count = await db.KafkaConsumerLags.CountAsync();
        count.Should().Be(0);
    }

    [Fact]
    public async Task SaveConsumerGroupLagsAsync_WithLags_SavesAll()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        List<KafkaConsumerGroupLagEntity> lags = new List<KafkaConsumerGroupLagEntity>
        {
            new KafkaConsumerGroupLagEntity { CollectedAt = DateTimeOffset.UtcNow, GroupId = "group1", GroupState = "Stable", TopicName = "test_topic", PartitionId = 0, CommittedOffset = 90, LatestOffset = 100, Lag = 10 },
            new KafkaConsumerGroupLagEntity { CollectedAt = DateTimeOffset.UtcNow, GroupId = "group1", GroupState = "Stable", TopicName = "test_topic", PartitionId = 1, CommittedOffset = 180, LatestOffset = 200, Lag = 20 }
        };

        // Act
        await repo.SaveConsumerGroupLagsAsync(lags, CancellationToken.None);

        // Assert
        int count = await db.KafkaConsumerLags.CountAsync();
        count.Should().Be(2);
    }

    [Fact]
    public async Task RecordStageTimingAsync_SavesTiming()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        PipelineStageTimingEntity timing = new PipelineStageTimingEntity
        {
            CorrelationId = Guid.NewGuid(),
            CuId = "CU1",
            StageName = "Ingestion",
            StartedAt = DateTimeOffset.UtcNow.AddSeconds(-1),
            CompletedAt = DateTimeOffset.UtcNow,
            DurationMs = 1000
        };

        // Act
        await repo.RecordStageTimingAsync(timing, CancellationToken.None);

        // Assert
        int count = await db.PipelineStageTimings.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveDlqEventAsync_SavesDlqEvent()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        DlqEventEntity dlqEvent = new DlqEventEntity
        {
            TopicName = "cu1_ingestion_dlq",
            StageName = "Ingestion",
            CuId = "CU1",
            CorrelationId = Guid.NewGuid(),
            Payload = "{}",
            OccurredAt = DateTimeOffset.UtcNow
        };

        // Act
        await repo.SaveDlqEventAsync(dlqEvent, CancellationToken.None);

        // Assert
        int count = await db.DlqEvents.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task UpdateBatchJourneyAsync_NewCorrelationId_InsertsRow()
    {
        // Arrange
        (KafkaMetricsRepository repo, PipelineDbContext db) = CreateRepo();
        Guid correlationId = Guid.NewGuid();
        BatchJourneyUpdate update = new BatchJourneyUpdate(
            CorrelationId: correlationId,
            CuId: "CU1",
            BlobName: "CU1/file.json",
            IngestedAt: DateTimeOffset.UtcNow,
            FinalStatus: "InProgress");

        // Act
        await repo.UpdateBatchJourneyAsync(update, CancellationToken.None);

        // Assert
        int count = await db.BatchJourneys.CountAsync();
        count.Should().Be(1);
        BatchJourneyEntity? saved = await db.BatchJourneys.FirstOrDefaultAsync(x => x.CorrelationId == correlationId);
        saved.Should().NotBeNull();
        saved!.CuId.Should().Be("CU1");
        saved.FinalStatus.Should().Be("InProgress");
    }

    [Fact]
    public async Task UpdateBatchJourneyAsync_ExistingCorrelationId_UpdatesRow()
    {
        // Arrange — use the same InMemory db for both operations so the update path can find the row
        DbContextOptions<PipelineDbContext> options = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        PipelineDbContext db = new PipelineDbContext(options);

        Mock<IDbContextFactory<PipelineDbContext>> factoryMock = new Mock<IDbContextFactory<PipelineDbContext>>();
        factoryMock
            .Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new PipelineDbContext(options));

        KafkaMetricsRepository repo = new KafkaMetricsRepository(factoryMock.Object);

        Guid correlationId = Guid.NewGuid();
        BatchJourneyUpdate insertUpdate = new BatchJourneyUpdate(
            CorrelationId: correlationId,
            CuId: "CU1",
            BlobName: "CU1/file.json",
            IngestedAt: DateTimeOffset.UtcNow,
            FinalStatus: "InProgress");

        BatchJourneyUpdate updateUpdate = new BatchJourneyUpdate(
            CorrelationId: correlationId,
            FinalStatus: "Completed");

        // Act — first call inserts, second call updates
        await repo.UpdateBatchJourneyAsync(insertUpdate, CancellationToken.None);
        await repo.UpdateBatchJourneyAsync(updateUpdate, CancellationToken.None);

        // Assert
        int count = await db.BatchJourneys.CountAsync();
        count.Should().Be(1);
        BatchJourneyEntity? saved = await db.BatchJourneys.FirstOrDefaultAsync(x => x.CorrelationId == correlationId);
        saved.Should().NotBeNull();
        saved!.FinalStatus.Should().Be("Completed");
    }
}
