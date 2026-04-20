using Prism.Pipeline.Core.Readers;

namespace Prism.Pipeline.Core.Tests.Readers;

public sealed class JsonFileReaderTests
{
    private readonly JsonFileReader _reader = new();

    [Fact]
    public async Task ReadAsync_ValidJsonFile_ReturnsAllRows()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.json");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReadAsync_ValidJsonFile_MapsFieldsCorrectly()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.json");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);
        IReadOnlyDictionary<string, string> first = result[0];

        first["MEMBER_ID"].Should().Be("CUA-2001");
        first["FIRST_NAME"].Should().Be("Alice");
    }

    [Fact]
    public async Task ReadAsync_InlineArray_ReturnsRecords()
    {
        string json = """[{"MEMBER_ID":"X1","FIRST_NAME":"Test"}]""";
        string tempFile = Path.GetTempFileName();
        string jsonFile = Path.ChangeExtension(tempFile, ".json");
        await File.WriteAllTextAsync(jsonFile, json);

        try
        {
            IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(jsonFile);
            result.Should().HaveCount(1);
            result[0]["MEMBER_ID"].Should().Be("X1");
        }
        finally
        {
            File.Delete(jsonFile);
        }
    }
}
