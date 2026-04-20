using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Persistence.Tests.Repositories;

public sealed class CanonicalRepositoryTests
{
    private static CanonicalDbContext CreateContext(string dbName)
    {
        DbContextOptions<CanonicalDbContext> options = new DbContextOptionsBuilder<CanonicalDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;
        return new CanonicalDbContext(options);
    }

    private static CanonicalPipelineResult BuildResult(
        string cuId = "CU_TEST",
        string batchId = "BATCH-001",
        int memberCount = 1)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

        List<CuMember> members = Enumerable.Range(1, memberCount).Select(i => new CuMember
        {
            CuId             = cuId,
            MemberId         = $"M{i:D3}",
            FirstName        = "Jane",
            LastName         = "Doe",
            DateOfBirth      = new DateOnly(1980, 1, 1),
            IngestionBatchId = batchId,
            EffectiveDate    = today
        }).ToList();

        List<CuAccount> accounts = new List<CuAccount>
        {
            new CuAccount
            {
                CuId             = cuId,
                AccountId        = $"{cuId}-M001-S0",
                MemberId         = "M001",
                AccountType      = AccountType.Share,
                OpenDate         = today,
                Balance          = 5000m,
                IngestionBatchId = batchId,
                EffectiveDate    = today
            }
        };

        List<CuLoan> loans = new List<CuLoan>();
        List<CuTransaction> transactions = new List<CuTransaction>();
        List<CuJointOwner> jointOwners = new List<CuJointOwner>();

        IngestionBatch batch = new IngestionBatch
        {
            IngestionBatchId = batchId,
            CuId             = cuId,
            RunType          = BatchRunType.Onboarding,
            SourceFilePath   = "inbox/CU_TEST/export.json",
            Status           = BatchStatus.Succeeded,
            RowsRead         = memberCount
        };

        CuRegistry registry = new CuRegistry
        {
            CuId             = cuId,
            CuName           = "Test Credit Union",
            SourceFileFormat = SourceFileFormat.Json,
            OnboardingStatus = OnboardingStatus.Active
        };

        return CanonicalPipelineResult.Success(
            creditUnionId: cuId,
            sourceFilePath: "inbox/CU_TEST/export.json",
            members: members,
            accounts: accounts,
            loans: loans,
            transactions: transactions,
            jointOwners: jointOwners,
            batch: batch,
            registry: registry);
    }

    [Fact]
    public async Task SaveAsync_NewResult_SavesRegistryRow()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        CanonicalRepository repository = new CanonicalRepository(context);
        CanonicalPipelineResult result = BuildResult("CU1");

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int count = await context.CuRegistry.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_NewResult_SavesIngestionBatch()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        CanonicalRepository repository = new CanonicalRepository(context);
        CanonicalPipelineResult result = BuildResult("CU1", "BATCH-A");

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int count = await context.IngestionBatches.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_WithMembers_SavesAllMembers()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        CanonicalRepository repository = new CanonicalRepository(context);
        CanonicalPipelineResult result = BuildResult("CU1", "BATCH-001", memberCount: 3);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int count = await context.CuMembers.CountAsync();
        count.Should().Be(3);
    }

    [Fact]
    public async Task SaveAsync_WithAccounts_SavesAccounts()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        CanonicalRepository repository = new CanonicalRepository(context);
        CanonicalPipelineResult result = BuildResult("CU1");

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int count = await context.CuAccounts.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_CalledTwiceWithSameMember_UpsertsNotDuplicates()
    {
        // Arrange — use same options instance so second call sees first call's data
        DbContextOptions<CanonicalDbContext> options = new DbContextOptionsBuilder<CanonicalDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        CanonicalPipelineResult result = BuildResult("CU1", "BATCH-001");

        // Act — first save inserts, second save should upsert (update), not duplicate
        await using (CanonicalDbContext ctx1 = new CanonicalDbContext(options))
        {
            await new CanonicalRepository(ctx1).SaveAsync(result, CancellationToken.None);
        }

        await using (CanonicalDbContext ctx2 = new CanonicalDbContext(options))
        {
            await new CanonicalRepository(ctx2).SaveAsync(result, CancellationToken.None);
        }

        // Assert — still only 1 member, not 2
        await using CanonicalDbContext ctx3 = new CanonicalDbContext(options);
        int memberCount = await ctx3.CuMembers.CountAsync();
        memberCount.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_WithTransactions_SavesTransactions()
    {
        // Arrange
        CanonicalDbContext context = CreateContext(Guid.NewGuid().ToString());
        CanonicalRepository repository = new CanonicalRepository(context);

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        string cuId = "CU_TX";
        string batchId = "BATCH-TX";

        List<CuMember> members = new List<CuMember>
        {
            new CuMember
            {
                CuId             = cuId,
                MemberId         = "M001",
                FirstName        = "John",
                LastName         = "Smith",
                DateOfBirth      = new DateOnly(1975, 6, 15),
                IngestionBatchId = batchId,
                EffectiveDate    = today
            }
        };

        List<CuTransaction> transactions = new List<CuTransaction>
        {
            new CuTransaction
            {
                CuId             = cuId,
                TransactionId    = "TXN-001",
                AccountId        = $"{cuId}-M001-S0",
                MemberId         = "M001",
                TransactionDate  = DateTime.UtcNow,
                Amount           = 500m,
                TransactionType  = TransactionType.DirectDeposit,
                IngestionBatchId = batchId
            }
        };

        IngestionBatch batch = new IngestionBatch
        {
            IngestionBatchId = batchId,
            CuId             = cuId,
            RunType          = BatchRunType.Bau,
            SourceFilePath   = "inbox/export.json",
            Status           = BatchStatus.Succeeded
        };

        CuRegistry registry = new CuRegistry
        {
            CuId             = cuId,
            CuName           = "CU TX",
            SourceFileFormat = SourceFileFormat.Json,
            OnboardingStatus = OnboardingStatus.Active
        };

        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            cuId, "inbox/export.json",
            members, new List<CuAccount>(), new List<CuLoan>(),
            transactions, new List<CuJointOwner>(), batch, registry);

        // Act
        await repository.SaveAsync(result, CancellationToken.None);

        // Assert
        int count = await context.CuTransactions.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task SaveAsync_DuplicateTransactionId_SkipsExistingTransaction()
    {
        // Arrange
        DbContextOptions<CanonicalDbContext> options = new DbContextOptionsBuilder<CanonicalDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        string cuId = "CU_DUP";
        string batchId = "BATCH-DUP";

        CuMember member = new CuMember
        {
            CuId             = cuId,
            MemberId         = "M001",
            FirstName        = "Jane",
            LastName         = "Doe",
            DateOfBirth      = new DateOnly(1980, 1, 1),
            IngestionBatchId = batchId,
            EffectiveDate    = today
        };

        CuTransaction txn = new CuTransaction
        {
            CuId             = cuId,
            TransactionId    = "TXN-DUPE",
            AccountId        = "ACC-001",
            MemberId         = "M001",
            TransactionDate  = DateTime.UtcNow,
            Amount           = 100m,
            TransactionType  = TransactionType.Ach,
            IngestionBatchId = batchId
        };

        IngestionBatch batch = new IngestionBatch
        {
            IngestionBatchId = batchId,
            CuId             = cuId,
            RunType          = BatchRunType.Bau,
            SourceFilePath   = "file.json",
            Status           = BatchStatus.Succeeded
        };

        CuRegistry registry = new CuRegistry
        {
            CuId             = cuId,
            CuName           = "CU Dup",
            SourceFileFormat = SourceFileFormat.Json,
            OnboardingStatus = OnboardingStatus.Active
        };

        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            cuId, "file.json",
            new List<CuMember> { member },
            new List<CuAccount>(), new List<CuLoan>(),
            new List<CuTransaction> { txn },
            new List<CuJointOwner>(), batch, registry);

        // Act — save twice; second save should skip already-existing TXN-DUPE
        await using (CanonicalDbContext ctx1 = new CanonicalDbContext(options))
            await new CanonicalRepository(ctx1).SaveAsync(result, CancellationToken.None);

        await using (CanonicalDbContext ctx2 = new CanonicalDbContext(options))
            await new CanonicalRepository(ctx2).SaveAsync(result, CancellationToken.None);

        // Assert — still only 1 transaction, not 2
        await using CanonicalDbContext ctx3 = new CanonicalDbContext(options);
        int count = await ctx3.CuTransactions.CountAsync();
        count.Should().Be(1);
    }
}
