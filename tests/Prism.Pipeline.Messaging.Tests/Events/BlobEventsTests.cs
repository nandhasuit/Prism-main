using Prism.Pipeline.Messaging.Events;

namespace Prism.Pipeline.Messaging.Tests.Events;

public sealed class BlobEventsTests
{
    [Fact]
    public void BlobDiscoveredEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        string blobUri = "https://storage.example.com/blob/members.csv";
        string fileName = "members.csv";
        DateTimeOffset discoveredAt = DateTimeOffset.UtcNow;
        Guid correlationId = Guid.NewGuid();

        // Act
        BlobDiscoveredEvent evt = new(cuId, blobUri, fileName, discoveredAt, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BlobUri.Should().Be(blobUri);
        evt.FileName.Should().Be(fileName);
        evt.DiscoveredAt.Should().Be(discoveredAt);
        evt.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void BlobDownloadCompletedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        string tempFilePath = "/tmp/members.csv";
        string fileExtension = ".csv";
        Guid correlationId = Guid.NewGuid();
        string originalBlobName = "members.csv";

        // Act
        BlobDownloadCompletedEvent evt = new(cuId, tempFilePath, fileExtension, correlationId, originalBlobName);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.TempFilePath.Should().Be(tempFilePath);
        evt.FileExtension.Should().Be(fileExtension);
        evt.CorrelationId.Should().Be(correlationId);
        evt.OriginalBlobName.Should().Be(originalBlobName);
    }

    [Fact]
    public void BlobDownloadCompletedEvent_OriginalBlobName_DefaultIsEmpty()
    {
        // Arrange / Act
        BlobDownloadCompletedEvent evt = new("cu1", "/tmp/file.csv", ".csv", Guid.NewGuid());

        // Assert
        evt.OriginalBlobName.Should().Be(string.Empty);
    }

    [Fact]
    public void BlobDownloadFailedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        string blobUri = "https://storage.example.com/blob/members.csv";
        string errorMessage = "Connection timed out";
        int attemptNumber = 2;
        Guid correlationId = Guid.NewGuid();

        // Act
        BlobDownloadFailedEvent evt = new(cuId, blobUri, errorMessage, attemptNumber, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BlobUri.Should().Be(blobUri);
        evt.ErrorMessage.Should().Be(errorMessage);
        evt.AttemptNumber.Should().Be(attemptNumber);
        evt.CorrelationId.Should().Be(correlationId);
    }
}
