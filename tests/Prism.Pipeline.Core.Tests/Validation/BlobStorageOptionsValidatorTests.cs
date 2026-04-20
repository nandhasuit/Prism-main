using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Validation;

namespace Prism.Pipeline.Core.Tests.Validation;

public sealed class BlobStorageOptionsValidatorTests
{
    private static BlobStorageOptionsValidator CreateValidator() => new BlobStorageOptionsValidator();

    [Fact]
    public void Validate_ConnectionStringSet_WithContainerName_ReturnsSuccess()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            ConnectionString = "DefaultEndpointsProtocol=https;AccountName=test",
            ContainerName    = "my-container"
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_AccountUriSet_WithContainerName_ReturnsSuccess()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            AccountUri    = "https://myaccount.blob.core.windows.net",
            ContainerName = "my-container"
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Validate_NeitherAuthMethodSet_ReturnsFail()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            ConnectionString = null,
            AccountUri       = null,
            ContainerName    = "my-container"
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_OnlyContainerName_NoAuth_ReturnsFail()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            ContainerName = "my-container"
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_ConnectionStringSet_MissingContainerName_ReturnsFail()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            ConnectionString = "DefaultEndpointsProtocol=https;AccountName=test",
            ContainerName    = ""
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_AccountUriSet_MissingContainerName_ReturnsFail()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            AccountUri    = "https://myaccount.blob.core.windows.net",
            ContainerName = ""
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }

    [Fact]
    public void Validate_WhitespaceConnectionString_TreatedAsEmpty()
    {
        // Arrange
        BlobStorageOptions options = new BlobStorageOptions
        {
            ConnectionString = "   ",
            AccountUri       = null,
            ContainerName    = "my-container"
        };

        // Act
        ValidateOptionsResult result = CreateValidator().Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
    }
}
