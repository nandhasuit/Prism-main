using Prism.Pipeline.Messaging.Events;

namespace Prism.Pipeline.Messaging.Tests.Events;

public sealed class TransformEventsTests
{
    [Fact]
    public void TransformCompletedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        int memberCount = 200;
        int errorCount = 5;
        string resultFilePath = "/tmp/output.json";
        Guid correlationId = Guid.NewGuid();
        string originalBlobName = "members.csv";

        // Act
        TransformCompletedEvent evt = new(cuId, batchId, memberCount, errorCount, resultFilePath, correlationId, originalBlobName);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.MemberCount.Should().Be(memberCount);
        evt.ErrorCount.Should().Be(errorCount);
        evt.ResultFilePath.Should().Be(resultFilePath);
        evt.CorrelationId.Should().Be(correlationId);
        evt.OriginalBlobName.Should().Be(originalBlobName);
    }

    [Fact]
    public void TransformCompletedEvent_OriginalBlobName_DefaultIsEmpty()
    {
        // Arrange / Act
        TransformCompletedEvent evt = new("cu1", Guid.NewGuid(), 10, 0, "/tmp/out.json", Guid.NewGuid());

        // Assert
        evt.OriginalBlobName.Should().Be(string.Empty);
    }

    [Fact]
    public void MemberTransformFailedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string memberNumber = "MBR-001";
        string errorMessage = "Invalid date format";
        Guid correlationId = Guid.NewGuid();

        // Act
        MemberTransformFailedEvent evt = new(cuId, batchId, memberNumber, errorMessage, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.MemberNumber.Should().Be(memberNumber);
        evt.ErrorMessage.Should().Be(errorMessage);
        evt.CorrelationId.Should().Be(correlationId);
    }
}
