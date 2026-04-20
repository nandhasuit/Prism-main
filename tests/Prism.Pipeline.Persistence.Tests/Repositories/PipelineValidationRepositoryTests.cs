using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Validation.Models;

namespace Prism.Pipeline.Persistence.Tests.Repositories;

public sealed class PipelineValidationRepositoryTests
{
    private static CanonicalDbContext CreateContext(string dbName)
    {
        DbContextOptions<CanonicalDbContext> options = new DbContextOptionsBuilder<CanonicalDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new CanonicalDbContext(options);
    }

    // ── QueryProdSnapshotAsync ─────────────────────────────────────────────────

    [Fact]
    public async Task QueryProdSnapshotAsync_EmptyDb_ReturnsZeroCounts()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        // Act
        DataSnapshot snapshot = await repository.QueryProdSnapshotAsync("CU1", "BATCH-001", CancellationToken.None);

        // Assert
        snapshot.MemberCount.Should().Be(0);
        snapshot.AccountCount.Should().Be(0);
        snapshot.LoanCount.Should().Be(0);
        snapshot.TransactionCount.Should().Be(0);
        snapshot.JointOwnerCount.Should().Be(0);
    }

    [Fact]
    public async Task QueryProdSnapshotAsync_WithMatchingMembers_ReturnsCorrectMemberCount()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        string cuId = "CU1";
        string batchId = "BATCH-001";

        context.CuMembers.AddRange(
            new CuMemberEntity { CuId = cuId, MemberId = "M001", FirstName = "Jane", LastName = "Doe", DateOfBirth = new DateOnly(1980, 1, 1), MemberStatus = "Active", IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) },
            new CuMemberEntity { CuId = cuId, MemberId = "M002", FirstName = "John", LastName = "Smith", DateOfBirth = new DateOnly(1975, 5, 10), MemberStatus = "Active", IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) },
            // Different batch — should NOT be counted
            new CuMemberEntity { CuId = cuId, MemberId = "M003", FirstName = "Alice", LastName = "Brown", DateOfBirth = new DateOnly(1990, 3, 20), MemberStatus = "Active", IngestionBatchId = "OTHER-BATCH", EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) }
        );
        await context.SaveChangesAsync();

        // Act
        DataSnapshot snapshot = await repository.QueryProdSnapshotAsync(cuId, batchId, CancellationToken.None);

        // Assert
        snapshot.MemberCount.Should().Be(2);
        snapshot.AccountCount.Should().Be(0);
    }

    [Fact]
    public async Task QueryProdSnapshotAsync_WithMatchingAccounts_ReturnsCorrectAccountCount()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        string cuId = "CU1";
        string batchId = "BATCH-ACC";

        context.CuAccounts.AddRange(
            new CuAccountEntity { CuId = cuId, AccountId = "ACC-001", MemberId = "M001", AccountType = "Share", OpenDate = DateOnly.FromDateTime(DateTime.UtcNow), AccountStatus = "Active", Balance = 1000m, IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) },
            new CuAccountEntity { CuId = cuId, AccountId = "ACC-002", MemberId = "M001", AccountType = "Draft/Checking", OpenDate = DateOnly.FromDateTime(DateTime.UtcNow), AccountStatus = "Active", Balance = 500m, IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) }
        );
        await context.SaveChangesAsync();

        // Act
        DataSnapshot snapshot = await repository.QueryProdSnapshotAsync(cuId, batchId, CancellationToken.None);

        // Assert
        snapshot.AccountCount.Should().Be(2);
        snapshot.MemberCount.Should().Be(0);
    }

    [Fact]
    public async Task QueryProdSnapshotAsync_FiltersByCuId()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        string batchId = "BATCH-CU";

        context.CuMembers.AddRange(
            new CuMemberEntity { CuId = "CU1", MemberId = "M001", FirstName = "Jane", LastName = "Doe", DateOfBirth = new DateOnly(1980, 1, 1), MemberStatus = "Active", IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) },
            new CuMemberEntity { CuId = "CU2", MemberId = "M001", FirstName = "Bob", LastName = "Jones", DateOfBirth = new DateOnly(1985, 7, 4), MemberStatus = "Active", IngestionBatchId = batchId, EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow) }
        );
        await context.SaveChangesAsync();

        // Act — query for CU1 only
        DataSnapshot snapshot = await repository.QueryProdSnapshotAsync("CU1", batchId, CancellationToken.None);

        // Assert — only CU1's member is counted
        snapshot.MemberCount.Should().Be(1);
    }

    [Fact]
    public async Task QueryProdSnapshotAsync_StageIsSetToProd()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        // Act
        DataSnapshot snapshot = await repository.QueryProdSnapshotAsync("CU1", "BATCH-001", CancellationToken.None);

        // Assert
        snapshot.Stage.Should().Be(DataSnapshot.Stages.Prod);
    }

    // ── SaveReportAsync ───────────────────────────────────────────────────────

    [Fact]
    public async Task SaveReportAsync_NewReport_SavesToDb()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        PipelineValidationReport report = BuildMinimalReport("BATCH-SAVE-001", "CU1");

        // Act
        await repository.SaveReportAsync(report, CancellationToken.None);

        // Assert
        int count = await context.PipelineValidationReports.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveReportAsync_ExistingReport_UpdatesInPlace()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        string batchId = "BATCH-UPD-001";
        PipelineValidationReport report = BuildMinimalReport(batchId, "CU1");

        // Act — save twice with same IngestionBatchId
        await repository.SaveReportAsync(report, CancellationToken.None);
        await repository.SaveReportAsync(report, CancellationToken.None);

        // Assert — only one row (upserted, not duplicated)
        int count = await context.PipelineValidationReports.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveReportAsync_SavedReport_HasCorrectCuId()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        PipelineValidationRepository repository = new PipelineValidationRepository(context);

        PipelineValidationReport report = BuildMinimalReport("BATCH-CU-001", "CU_EXPECTED");

        // Act
        await repository.SaveReportAsync(report, CancellationToken.None);

        // Assert
        PipelineValidationReportEntity? saved = await context.PipelineValidationReports.FirstOrDefaultAsync();
        saved.Should().NotBeNull();
        saved!.CuId.Should().Be("CU_EXPECTED");
    }

    // ── Builder helper ────────────────────────────────────────────────────────

    private static PipelineValidationReport BuildMinimalReport(string batchId, string cuId)
    {
        DataSnapshot empty = new DataSnapshot { Stage = DataSnapshot.Stages.Source };

        ValidationGate passedGate = new ValidationGate
        {
            GateId      = "G1",
            Description = "Source → Transformed",
            Passed      = true
        };

        return new PipelineValidationReport
        {
            IngestionBatchId     = batchId,
            CuId                 = cuId,
            SourceFileName       = "export.json",
            ReportedAt           = DateTime.UtcNow,
            OverallStatus        = PipelineValidationStatus.Pass,
            AllGatesPassed       = true,
            TotalErrors          = 0,
            TotalWarnings        = 0,
            SourceSnapshot       = empty,
            TransformedSnapshot  = empty,
            ReadyForProdSnapshot = empty,
            ProdSnapshot         = empty,
            Gate1_SourceToTransformed    = passedGate,
            Gate2_SourceToReadyForProd   = passedGate,
            Gate3_SourceToProd           = passedGate,
        };
    }
}
