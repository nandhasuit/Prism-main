using Prism.Pipeline.Core.Exceptions;

namespace Prism.Pipeline.Core.Tests.Exceptions;

public sealed class PipelineExceptionTests
{
    [Fact]
    public void Constructor_SetsMessage()
    {
        // Arrange
        string message = "Something went wrong";

        // Act
        PipelineException exception = new PipelineException("CU1", "/files/data.csv", message);

        // Assert
        exception.Message.Should().Be(message);
    }

    [Fact]
    public void Constructor_SetsCreditUnionId()
    {
        // Arrange
        string creditUnionId = "CU_ALPHA";

        // Act
        PipelineException exception = new PipelineException(creditUnionId, "/files/data.csv", "error");

        // Assert
        exception.CreditUnionId.Should().Be(creditUnionId);
    }

    [Fact]
    public void Constructor_SetsFilePath()
    {
        // Arrange
        string filePath = "/files/members.csv";

        // Act
        PipelineException exception = new PipelineException("CU1", filePath, "error");

        // Assert
        exception.FilePath.Should().Be(filePath);
    }

    [Fact]
    public void Constructor_WithNullFilePath_SetsNullFilePath()
    {
        // Arrange & Act
        PipelineException exception = new PipelineException("CU1", null, "error");

        // Assert
        exception.FilePath.Should().BeNull();
    }

    [Fact]
    public void Constructor_WithInnerException_SetsInnerException()
    {
        // Arrange
        InvalidOperationException inner = new InvalidOperationException("inner error");

        // Act
        PipelineException exception = new PipelineException("CU1", "/files/data.csv", "outer error", inner);

        // Assert
        exception.InnerException.Should().BeSameAs(inner);
    }

    [Fact]
    public void Constructor_WithNoInnerException_InnerExceptionIsNull()
    {
        // Arrange & Act
        PipelineException exception = new PipelineException("CU1", "/files/data.csv", "error");

        // Assert
        exception.InnerException.Should().BeNull();
    }
}
