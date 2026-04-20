using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Exceptions;
using Prism.Pipeline.Core.Readers;

namespace Prism.Pipeline.Core.Tests.Readers;

public sealed class FileReaderFactoryTests
{
    private static FileReaderFactory BuildFactory() =>
        new([new CsvFileReader(), new JsonFileReader(), new XmlFileReader(), new ExcelFileReader()]);

    [Theory]
    [InlineData("file.csv")]
    [InlineData("file.CSV")]
    [InlineData("file.json")]
    [InlineData("file.JSON")]
    [InlineData("file.xml")]
    [InlineData("file.xlsx")]
    [InlineData("file.xls")]
    public void GetReader_KnownExtension_ReturnsReader(string fileName)
    {
        FileReaderFactory factory = BuildFactory();
        IFileReader reader = factory.GetReader(fileName);
        reader.Should().NotBeNull();
    }

    [Fact]
    public void GetReader_UnknownExtension_ThrowsUnsupportedFileFormatException()
    {
        FileReaderFactory factory = BuildFactory();
        Action act = () => factory.GetReader("file.pdf");
        act.Should().Throw<UnsupportedFileFormatException>()
            .Which.Extension.Should().Be(".pdf");
    }

    [Theory]
    [InlineData(".csv", true)]
    [InlineData(".xlsx", true)]
    [InlineData(".pdf", false)]
    public void IsSupported_ReturnsCorrectResult(string extension, bool expected)
    {
        FileReaderFactory factory = BuildFactory();
        factory.IsSupported(extension).Should().Be(expected);
    }
}
