using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.Core.Tests.Models;

public sealed class CanonicalPipelineResultTests
{
    private static IngestionBatch BuildBatch() =>
        new IngestionBatch
        {
            IngestionBatchId = "batch-1",
            CuId             = "CU1",
            RunType          = "BAU",
            SourceFilePath   = "file.json"
        };

    private static CuRegistry BuildRegistry() =>
        new CuRegistry
        {
            CuId             = "CU1",
            CuName           = "Test CU",
            SourceFileFormat = "json"
        };

    [Fact]
    public void Success_IsSuccessIsTrue()
    {
        // Arrange
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            "CU1", "file.json",
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Success_ErrorsIsEmpty()
    {
        // Arrange
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            "CU1", "file.json",
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry);

        // Assert
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Success_SetsMetadata()
    {
        // Arrange
        string creditUnionId = "CU1";
        string sourceFilePath = "file.json";
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            creditUnionId, sourceFilePath,
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry);

        // Assert
        result.CreditUnionId.Should().Be(creditUnionId);
        result.SourceFilePath.Should().Be(sourceFilePath);
        result.Batch.Should().Be(batch);
        result.Registry.Should().Be(registry);
    }

    [Fact]
    public void Success_SetsAllCollections()
    {
        // Arrange
        List<CuMember> members = new List<CuMember>();
        List<CuAccount> accounts = new List<CuAccount>();
        List<CuLoan> loans = new List<CuLoan>();
        List<CuTransaction> transactions = new List<CuTransaction>();
        List<CuJointOwner> jointOwners = new List<CuJointOwner>();
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            "CU1", "file.json",
            members, accounts, loans, transactions, jointOwners, batch, registry);

        // Assert
        result.Members.Should().BeSameAs(members);
        result.Accounts.Should().BeSameAs(accounts);
        result.Loans.Should().BeSameAs(loans);
        result.Transactions.Should().BeSameAs(transactions);
        result.JointOwners.Should().BeSameAs(jointOwners);
    }

    [Fact]
    public void Partial_IsSuccessIsFalse()
    {
        // Arrange
        List<PipelineError> errors = new List<PipelineError>
        {
            new PipelineError { RowIndex = 0, Message = "mapping error" }
        };
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Partial(
            "CU1", "file.json",
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry, errors);

        // Assert
        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Partial_SetsErrors()
    {
        // Arrange
        List<PipelineError> errors = new List<PipelineError>
        {
            new PipelineError { RowIndex = 0, Message = "row 0 failed" },
            new PipelineError { RowIndex = 2, Message = "row 2 failed" }
        };
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Partial(
            "CU1", "file.json",
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry, errors);

        // Assert
        result.Errors.Should().BeSameAs(errors);
    }

    [Fact]
    public void ProcessedAt_IsCloseToUtcNow()
    {
        // Arrange
        DateTime before = DateTime.UtcNow;
        IngestionBatch batch = BuildBatch();
        CuRegistry registry = BuildRegistry();

        // Act
        CanonicalPipelineResult result = CanonicalPipelineResult.Success(
            "CU1", "file.json",
            new List<CuMember>(),
            new List<CuAccount>(),
            new List<CuLoan>(),
            new List<CuTransaction>(),
            new List<CuJointOwner>(),
            batch, registry);
        DateTime after = DateTime.UtcNow;

        // Assert
        result.ProcessedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }
}
