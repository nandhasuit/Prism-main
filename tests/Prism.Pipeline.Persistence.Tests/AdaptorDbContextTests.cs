using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Tests;

public sealed class PipelineDbContextTests
{
    private static PipelineDbContext CreateContext()
    {
        DbContextOptions<PipelineDbContext> options = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new PipelineDbContext(options);
    }

    [Fact]
    public void PipelineRunLogs_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<PipelineRunLogEntity> dbSet = context.PipelineRunLogs;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void MemberRecords_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<MemberRecordEntity> dbSet = context.MemberRecords;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void PipelineRunErrors_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<PipelineRunErrorEntity> dbSet = context.PipelineRunErrors;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void KafkaTopicOffsets_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<KafkaTopicOffsetEntity> dbSet = context.KafkaTopicOffsets;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void BatchJourneys_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<BatchJourneyEntity> dbSet = context.BatchJourneys;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public void DlqEvents_DbSet_IsAccessible()
    {
        // Arrange
        PipelineDbContext context = CreateContext();

        // Act
        DbSet<DlqEventEntity> dbSet = context.DlqEvents;

        // Assert
        dbSet.Should().NotBeNull();
    }

    [Fact]
    public async Task SaveChangesAsync_CanSaveAndRetrievePipelineRunLog()
    {
        // Arrange
        PipelineDbContext context = CreateContext();
        PipelineRunLogEntity entity = new PipelineRunLogEntity
        {
            CreditUnionId = "CU1",
            SourceFilePath = "inbox/CU1/members.csv",
            ProcessedAt = DateTimeOffset.UtcNow,
            TotalRows = 10,
            SuccessCount = 9,
            ErrorCount = 1,
            IsSuccess = false
        };

        // Act
        context.PipelineRunLogs.Add(entity);
        await context.SaveChangesAsync();

        PipelineRunLogEntity? saved = await context.PipelineRunLogs.FindAsync(entity.Id);

        // Assert
        saved.Should().NotBeNull();
        saved!.CreditUnionId.Should().Be("CU1");
        saved.SourceFilePath.Should().Be("inbox/CU1/members.csv");
        saved.TotalRows.Should().Be(10);
        saved.SuccessCount.Should().Be(9);
        saved.ErrorCount.Should().Be(1);
        saved.IsSuccess.Should().BeFalse();
    }
}
