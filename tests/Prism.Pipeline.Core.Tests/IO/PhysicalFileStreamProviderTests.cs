using Prism.Pipeline.Core.IO;

namespace Prism.Pipeline.Core.Tests.IO;

public sealed class PhysicalFileStreamProviderTests
{
    [Fact]
    public void OpenRead_ExistingFile_ReturnsReadableStream()
    {
        // Arrange
        string tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "test content");
        PhysicalFileStreamProvider provider = new PhysicalFileStreamProvider();

        try
        {
            // Act
            Stream stream = provider.OpenRead(tempFile);

            // Assert
            stream.Should().NotBeNull();
            stream.CanRead.Should().BeTrue();
            stream.Dispose();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void OpenRead_NonExistentFile_ThrowsFileNotFoundException()
    {
        // Arrange
        PhysicalFileStreamProvider provider = new PhysicalFileStreamProvider();
        string nonExistentPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv");

        // Act
        Action act = () => provider.OpenRead(nonExistentPath);

        // Assert
        act.Should().Throw<FileNotFoundException>();
    }
}
