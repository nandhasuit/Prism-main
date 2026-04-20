using Prism.Pipeline.Core.Exceptions;

namespace Prism.Pipeline.Core.Tests.Exceptions;

public sealed class UnsupportedFileFormatExceptionTests
{
    [Fact]
    public void Constructor_SetsExtension()
    {
        // Arrange
        string extension = ".xyz";
        List<string> supported = new List<string> { ".csv", ".json" };

        // Act
        UnsupportedFileFormatException exception = new UnsupportedFileFormatException(extension, supported);

        // Assert
        exception.Extension.Should().Be(extension);
    }

    [Fact]
    public void Constructor_SetsSupportedExtensions()
    {
        // Arrange
        string extension = ".xyz";
        List<string> supported = new List<string> { ".csv", ".json", ".xml" };

        // Act
        UnsupportedFileFormatException exception = new UnsupportedFileFormatException(extension, supported);

        // Assert
        exception.SupportedExtensions.Should().BeEquivalentTo(supported);
    }

    [Fact]
    public void Constructor_GeneratesDescriptiveMessage_ContainsExtension()
    {
        // Arrange
        string extension = ".abc";
        List<string> supported = new List<string> { ".csv" };

        // Act
        UnsupportedFileFormatException exception = new UnsupportedFileFormatException(extension, supported);

        // Assert
        exception.Message.Should().Contain(extension);
    }

    [Fact]
    public void Constructor_GeneratesDescriptiveMessage_ContainsSupportedExtensions()
    {
        // Arrange
        string extension = ".abc";
        List<string> supported = new List<string> { ".csv", ".json" };

        // Act
        UnsupportedFileFormatException exception = new UnsupportedFileFormatException(extension, supported);

        // Assert
        exception.Message.Should().Contain(".csv");
        exception.Message.Should().Contain(".json");
    }
}
