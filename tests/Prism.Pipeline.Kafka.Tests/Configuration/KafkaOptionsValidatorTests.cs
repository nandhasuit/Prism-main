using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;

namespace Prism.Pipeline.Kafka.Tests.Configuration;

public sealed class KafkaOptionsValidatorTests
{
    private readonly KafkaOptionsValidator _validator = new();

    [Fact]
    public void Validate_EmptyBootstrapServers_ReturnsFail()
    {
        // Arrange
        KafkaOptions options = new() { BootstrapServers = "" };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_WhitespaceBootstrapServers_ReturnsFail()
    {
        // Arrange
        KafkaOptions options = new() { BootstrapServers = "   " };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_NullBootstrapServers_ReturnsFail()
    {
        // Arrange
        KafkaOptions options = new() { BootstrapServers = null! };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_ValidBootstrapServers_ReturnsSuccess()
    {
        // Arrange
        KafkaOptions options = new() { BootstrapServers = "localhost:9092" };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_FailedResult_ContainsHelpfulMessage()
    {
        // Arrange
        KafkaOptions options = new() { BootstrapServers = "" };

        // Act
        ValidateOptionsResult result = _validator.Validate(null, options);

        // Assert
        result.FailureMessage.Should().Contain("BootstrapServers");
    }
}
