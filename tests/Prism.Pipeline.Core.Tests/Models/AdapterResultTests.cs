using Prism.Pipeline.Core.Models;

namespace Prism.Pipeline.Core.Tests.Models;

public sealed class PipelineResultTests
{
    private const string CuId     = "TEST_CU";
    private const string FilePath = "test/members.csv";

    [Fact]
    public void Success_SetsIsSuccessTrue()
    {
        PipelineResult result = PipelineResult.Success(CuId, FilePath, []);
        result.IsSuccess.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Success_SetsMetadata()
    {
        PipelineResult result = PipelineResult.Success(CuId, FilePath, []);
        result.CreditUnionId.Should().Be(CuId);
        result.SourceFilePath.Should().Be(FilePath);
    }

    [Fact]
    public void Partial_WithErrors_IsSuccessFalse()
    {
        PipelineError[] errors = new[] { new PipelineError { RowIndex = 0, Message = "Bad row" } };
        PipelineResult result = PipelineResult.Partial(CuId, FilePath, [], errors);
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCount(1);
    }

    [Fact]
    public void TotalRows_EqualsRecordsPlusErrors()
    {
        MemberRecord[] records = new[] { new MemberRecord { MemberId = "M1", CreditUnionId = CuId, FirstName = "Jane", LastName = "Doe" } };
        PipelineError[] errors  = new[] { new PipelineError { RowIndex = 1, Message = "err" } };

        PipelineResult result = PipelineResult.Partial(CuId, FilePath, records, errors);
        result.TotalRows.Should().Be(2);
    }

    [Fact]
    public void Failure_HasNoRecords_AndIsSuccessFalse()
    {
        PipelineError[] errors = new[] { new PipelineError { RowIndex = 0, Message = "fatal" } };
        PipelineResult result = PipelineResult.Failure(CuId, FilePath, errors);

        result.IsSuccess.Should().BeFalse();
        result.Records.Should().BeEmpty();
        result.Errors.Should().HaveCount(1);
    }

    [Fact]
    public void ProcessedAt_IsApproximatelyUtcNow()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        PipelineResult result = PipelineResult.Success(CuId, FilePath, []);
        DateTimeOffset after  = DateTimeOffset.UtcNow;

        result.ProcessedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }
}
