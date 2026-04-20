using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Persistence.Tests.Repositories;

public sealed class PipelineResultRepositoryTests
{
    private static PipelineDbContext CreateContext(string dbName)
    {
        DbContextOptions<PipelineDbContext> options = new DbContextOptionsBuilder<PipelineDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new PipelineDbContext(options);
    }

    [Fact]
    public async Task SaveAsync_SuccessResult_SavesRunLog()
    {
        // Arrange
        PipelineDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineResultRepository repository = new PipelineResultRepository(context);
        List<MemberRecord> records = new List<MemberRecord>
        {
            new MemberRecord
            {
                MemberId = "M001",
                CreditUnionId = "CU1",
                FirstName = "John",
                LastName = "Doe",
                ProcessedAt = DateTimeOffset.UtcNow
            }
        };
        PipelineResult result = PipelineResult.Success("CU1", "file.csv", records);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int runLogCount = await context.PipelineRunLogs.CountAsync();
        runLogCount.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_SuccessResult_SavesMemberRecords()
    {
        // Arrange
        PipelineDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineResultRepository repository = new PipelineResultRepository(context);
        List<MemberRecord> records = new List<MemberRecord>
        {
            new MemberRecord
            {
                MemberId = "M001",
                CreditUnionId = "CU1",
                FirstName = "John",
                LastName = "Doe",
                ProcessedAt = DateTimeOffset.UtcNow
            },
            new MemberRecord
            {
                MemberId = "M002",
                CreditUnionId = "CU1",
                FirstName = "Jane",
                LastName = "Smith",
                ProcessedAt = DateTimeOffset.UtcNow
            }
        };
        PipelineResult result = PipelineResult.Success("CU1", "file.csv", records);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int memberCount = await context.MemberRecords.CountAsync();
        memberCount.Should().Be(2);
    }

    [Fact]
    public async Task SaveAsync_PartialResult_SavesErrors()
    {
        // Arrange
        PipelineDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineResultRepository repository = new PipelineResultRepository(context);
        List<MemberRecord> records = new List<MemberRecord>
        {
            new MemberRecord
            {
                MemberId = "M001",
                CreditUnionId = "CU1",
                FirstName = "John",
                LastName = "Doe",
                ProcessedAt = DateTimeOffset.UtcNow
            }
        };
        List<PipelineError> errors = new List<PipelineError>
        {
            new PipelineError { RowIndex = 0, Message = "Field missing", Severity = ErrorSeverity.Error }
        };
        PipelineResult result = PipelineResult.Partial("CU1", "file.csv", records, errors);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int errorCount = await context.PipelineRunErrors.CountAsync();
        errorCount.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_EmptyRecords_SavesRunLogOnly()
    {
        // Arrange
        PipelineDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineResultRepository repository = new PipelineResultRepository(context);
        PipelineResult result = PipelineResult.Success("CU1", "file.csv", new List<MemberRecord>());

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int runLogCount = await context.PipelineRunLogs.CountAsync();
        int memberCount = await context.MemberRecords.CountAsync();
        runLogCount.Should().Be(1);
        memberCount.Should().Be(0);
    }

    [Fact]
    public async Task SaveAsync_SavedRunLog_HasCorrectCreditUnionId()
    {
        // Arrange
        PipelineDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineResultRepository repository = new PipelineResultRepository(context);
        List<MemberRecord> records = new List<MemberRecord>
        {
            new MemberRecord
            {
                MemberId = "M001",
                CreditUnionId = "CU_EXPECTED",
                FirstName = "John",
                LastName = "Doe",
                ProcessedAt = DateTimeOffset.UtcNow
            }
        };
        PipelineResult result = PipelineResult.Success("CU_EXPECTED", "file.csv", records);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        PipelineRunLogEntity? saved = await context.PipelineRunLogs.FirstOrDefaultAsync();
        saved.Should().NotBeNull();
        saved!.CreditUnionId.Should().Be("CU_EXPECTED");
    }
}
