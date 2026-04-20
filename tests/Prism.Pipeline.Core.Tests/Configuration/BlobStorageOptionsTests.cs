using Prism.Pipeline.Core.Configuration;

namespace Prism.Pipeline.Core.Tests.Configuration;

public sealed class BlobStorageOptionsTests
{
    [Fact]
    public void SectionName_IsCorrectValue()
    {
        // Assert
        BlobStorageOptions.SectionName.Should().Be("BlobStorage");
    }

    [Fact]
    public void ConnectionString_DefaultIsNull()
    {
        // Arrange & Act
        BlobStorageOptions options = new BlobStorageOptions { ContainerName = "container" };

        // Assert
        options.ConnectionString.Should().BeNull();
    }

    [Fact]
    public void AccountUri_DefaultIsNull()
    {
        // Arrange & Act
        BlobStorageOptions options = new BlobStorageOptions { ContainerName = "container" };

        // Assert
        options.AccountUri.Should().BeNull();
    }

    [Fact]
    public void Properties_CanBeSet()
    {
        // Arrange & Act
        BlobStorageOptions options = new BlobStorageOptions
        {
            ConnectionString = "DefaultEndpointsProtocol=https;AccountName=test",
            AccountUri       = "https://test.blob.core.windows.net",
            ContainerName    = "my-container"
        };

        // Assert
        options.ConnectionString.Should().Be("DefaultEndpointsProtocol=https;AccountName=test");
        options.AccountUri.Should().Be("https://test.blob.core.windows.net");
        options.ContainerName.Should().Be("my-container");
    }
}
