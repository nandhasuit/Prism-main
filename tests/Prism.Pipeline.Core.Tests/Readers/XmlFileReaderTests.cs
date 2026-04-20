using Prism.Pipeline.Core.Readers;

namespace Prism.Pipeline.Core.Tests.Readers;

public sealed class XmlFileReaderTests
{
    private readonly XmlFileReader _reader = new();

    [Fact]
    public async Task ReadAsync_ValidXmlFile_ReturnsAllRows()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.xml");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReadAsync_ValidXmlFile_MapsFieldsCorrectly()
    {
        string filePath = Path.Combine(
            AppContext.BaseDirectory, "TestData", "CREDIT_UNION_A", "members.xml");

        IReadOnlyList<IReadOnlyDictionary<string, string>> result = await _reader.ReadAsync(filePath);
        IReadOnlyDictionary<string, string> first = result[0];

        first["MEMBER_ID"].Should().Be("CUA-3001");
        first["FIRST_NAME"].Should().Be("Diana");
        first["ADDR_STATE"].Should().Be("WI");
    }
}
