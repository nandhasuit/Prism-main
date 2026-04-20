using Prism.Pipeline.Core.Exceptions;
using Prism.Pipeline.Core.Readers;

namespace Prism.Pipeline.Core.Tests.Readers;

public sealed class CsvFileReaderTests
{
    private readonly CsvFileReader _reader = new();

    [Fact]
    public async Task ReadAsync_ValidCsvFile_ReturnsAllRows()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.csv");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);

        result.Should().HaveCount(5);
    }

    [Fact]
    public async Task ReadAsync_ValidCsvFile_MapsHeadersCorrectly()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.csv");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);
        IReadOnlyDictionary<string, string> firstRow = result[0];

        firstRow.Should().ContainKey("MEMBER_ID");
        firstRow["MEMBER_ID"].Should().Be("CUA-1001");
        firstRow["FIRST_NAME"].Should().Be("Jane");
        firstRow["LAST_NAME"].Should().Be("Doe");
    }

    [Fact]
    public async Task ReadAsync_FileNotFound_ThrowsFileNotFoundException()
    {
        Func<Task> act = async () => await _reader.ReadAsync("does-not-exist.csv");

        await act.Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task ReadAsync_WrongExtension_ThrowsUnsupportedFileFormatException()
    {
        // Create a temp file with wrong extension
        string tempFile = Path.GetTempFileName();
        string wrongExtFile = Path.ChangeExtension(tempFile, ".xml");
        File.Move(tempFile, wrongExtFile);

        try
        {
            Func<Task> act = async () => await _reader.ReadAsync(wrongExtFile);
            await act.Should().ThrowAsync<UnsupportedFileFormatException>();
        }
        finally
        {
            File.Delete(wrongExtFile);
        }
    }

    [Fact]
    public void SupportedExtensions_ContainsCsv()
    {
        _reader.SupportedExtensions.Should().Contain(".csv");
    }
}
