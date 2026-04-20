using Prism.Pipeline.Messaging.Events;

namespace Prism.Pipeline.Messaging.Tests.Events;

public sealed class PublishingEventsTests
{
    [Fact]
    public void PublishCompletedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        int recordsPersisted = 195;
        Guid correlationId = Guid.NewGuid();

        // Act
        PublishCompletedEvent evt = new(cuId, batchId, recordsPersisted, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.RecordsPersisted.Should().Be(recordsPersisted);
        evt.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void PublishFailedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string errorMessage = "Database connection refused";
        Guid correlationId = Guid.NewGuid();

        // Act
        PublishFailedEvent evt = new(cuId, batchId, errorMessage, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.ErrorMessage.Should().Be(errorMessage);
        evt.CorrelationId.Should().Be(correlationId);
    }
}
