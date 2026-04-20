using Microsoft.Extensions.Logging;
using Prism.Pipeline.Core.Pipelines;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Readers;

namespace Prism.Pipeline.Core.Tests.Pipelines;

public sealed class PipelineBaseTests
{
    private sealed class StubFileReader : IFileReader
    {
        private readonly IReadOnlyList<IReadOnlyDictionary<string, string>> _rows;

        public StubFileReader(IReadOnlyList<IReadOnlyDictionary<string, string>> rows) => _rows = rows;

        public IReadOnlyList<string> SupportedExtensions => new[] { ".csv" };

        public bool IsSupported(string filePath) => true;

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadAsync(
            string filePath,
            CancellationToken ct = default)
            => Task.FromResult(_rows);
    }

    private sealed class StubPipeline : PipelineBase
    {
        private readonly Func<IReadOnlyDictionary<string, string>, int, MemberRecord> _mapFn;

        public StubPipeline(
            FileReaderFactory readerFactory,
            ILogger logger,
            Func<IReadOnlyDictionary<string, string>, int, MemberRecord> mapFn)
            : base(readerFactory, logger)
        {
            _mapFn = mapFn;
        }

        public override string CreditUnionId => "CU_TEST";

        protected override MemberRecord MapRecord(IReadOnlyDictionary<string, string> rawRow, int rowIndex)
            => _mapFn(rawRow, rowIndex);

        public static string CallRequireField(IReadOnlyDictionary<string, string> row, string field)
            => RequireField(row, field);

        public static string? CallOptionalField(IReadOnlyDictionary<string, string> row, string field)
            => OptionalField(row, field);
    }

    private static StubPipeline BuildPipeline(
        IReadOnlyList<IReadOnlyDictionary<string, string>> rows,
        Func<IReadOnlyDictionary<string, string>, int, MemberRecord> mapFn)
    {
        FileReaderFactory factory = new FileReaderFactory(new List<IFileReader> { new StubFileReader(rows) });
        ILogger logger = new Mock<ILogger>().Object;
        return new StubPipeline(factory, logger, mapFn);
    }

    private static MemberRecord BuildRecord(string memberId = "M1") =>
        new MemberRecord
        {
            MemberId       = memberId,
            CreditUnionId  = "CU_TEST",
            FirstName      = "Jane",
            LastName       = "Doe"
        };

    [Fact]
    public async Task ProcessFileAsync_AllRowsSucceed_ReturnsSuccessResult()
    {
        // Arrange
        List<IReadOnlyDictionary<string, string>> rows = new List<IReadOnlyDictionary<string, string>>
        {
            new Dictionary<string, string> { ["MemberId"] = "M1" },
            new Dictionary<string, string> { ["MemberId"] = "M2" }
        };

        StubPipeline pipeline = BuildPipeline(rows, (row, idx) => BuildRecord(row["MemberId"]));

        // Act
        PipelineResult result = await pipeline.ProcessFileAsync("test.csv");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Records.Should().HaveCount(2);
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task ProcessFileAsync_SomeRowsFail_ReturnsPartialResultWithErrors()
    {
        // Arrange
        List<IReadOnlyDictionary<string, string>> rows = new List<IReadOnlyDictionary<string, string>>
        {
            new Dictionary<string, string> { ["MemberId"] = "M1" },
            new Dictionary<string, string> { ["MemberId"] = "FAIL" },
            new Dictionary<string, string> { ["MemberId"] = "M3" }
        };

        StubPipeline pipeline = BuildPipeline(rows, (row, idx) =>
        {
            if (row["MemberId"] == "FAIL")
                throw new InvalidOperationException("deliberate mapping error");
            return BuildRecord(row["MemberId"]);
        });

        // Act
        PipelineResult result = await pipeline.ProcessFileAsync("test.csv");

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Records.Should().HaveCount(2);
        result.Errors.Should().HaveCount(1);
        result.Errors[0].RowIndex.Should().Be(1);
    }

    [Fact]
    public async Task ProcessFileAsync_EmptyFile_ReturnsSuccessWithNoRecords()
    {
        // Arrange
        List<IReadOnlyDictionary<string, string>> rows =
            new List<IReadOnlyDictionary<string, string>>();

        StubPipeline pipeline = BuildPipeline(rows, (row, idx) => BuildRecord());

        // Act
        PipelineResult result = await pipeline.ProcessFileAsync("empty.csv");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Records.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void RequireField_PresentAndNonEmpty_ReturnsValue()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string> { ["Name"] = "Alice" };

        // Act
        string value = StubPipeline.CallRequireField(row, "Name");

        // Assert
        value.Should().Be("Alice");
    }

    [Fact]
    public void RequireField_MissingField_ThrowsInvalidOperationException()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string>();

        // Act
        Action act = () => StubPipeline.CallRequireField(row, "Name");

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Name*");
    }

    [Fact]
    public void RequireField_EmptyValue_ThrowsInvalidOperationException()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string> { ["Name"] = "   " };

        // Act
        Action act = () => StubPipeline.CallRequireField(row, "Name");

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Name*");
    }

    [Fact]
    public void OptionalField_Present_ReturnsValue()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string> { ["Email"] = "a@b.com" };

        // Act
        string? value = StubPipeline.CallOptionalField(row, "Email");

        // Assert
        value.Should().Be("a@b.com");
    }

    [Fact]
    public void OptionalField_Missing_ReturnsNull()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string>();

        // Act
        string? value = StubPipeline.CallOptionalField(row, "Email");

        // Assert
        value.Should().BeNull();
    }

    [Fact]
    public void OptionalField_Blank_ReturnsNull()
    {
        // Arrange
        Dictionary<string, string> row = new Dictionary<string, string> { ["Email"] = "   " };

        // Act
        string? value = StubPipeline.CallOptionalField(row, "Email");

        // Assert
        value.Should().BeNull();
    }
}
