using Prism.Pipeline.Messaging.Events;

namespace Prism.Pipeline.Messaging.Tests.Events;

public sealed class BatchEventsTests
{
    [Fact]
    public void BatchOpenedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        DateTimeOffset openedAt = DateTimeOffset.UtcNow;
        Guid correlationId = Guid.NewGuid();

        // Act
        BatchOpenedEvent evt = new(cuId, batchId, openedAt, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.OpenedAt.Should().Be(openedAt);
        evt.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void BatchClosedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        int membersProcessed = 150;
        int membersFailed = 3;
        Guid correlationId = Guid.NewGuid();

        // Act
        BatchClosedEvent evt = new(cuId, batchId, membersProcessed, membersFailed, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.MembersProcessed.Should().Be(membersProcessed);
        evt.MembersFailed.Should().Be(membersFailed);
        evt.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void BatchAbortedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string reason = "Error threshold exceeded";
        int errorCount = 50;
        Guid correlationId = Guid.NewGuid();

        // Act
        BatchAbortedEvent evt = new(cuId, batchId, reason, errorCount, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.Reason.Should().Be(reason);
        evt.ErrorCount.Should().Be(errorCount);
        evt.CorrelationId.Should().Be(correlationId);
    }
}
