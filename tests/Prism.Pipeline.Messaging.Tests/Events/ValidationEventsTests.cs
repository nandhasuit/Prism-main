using Prism.Pipeline.Messaging.Events;

namespace Prism.Pipeline.Messaging.Tests.Events;

public sealed class ValidationEventsTests
{
    [Fact]
    public void SchemaValidationPassedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string resultFilePath = "/tmp/output.json";
        Guid correlationId = Guid.NewGuid();
        string originalBlobName = "members.csv";

        // Act
        SchemaValidationPassedEvent evt = new(cuId, batchId, resultFilePath, correlationId, originalBlobName);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.ResultFilePath.Should().Be(resultFilePath);
        evt.CorrelationId.Should().Be(correlationId);
        evt.OriginalBlobName.Should().Be(originalBlobName);
    }

    [Fact]
    public void SchemaValidationPassedEvent_OriginalBlobName_DefaultIsEmpty()
    {
        // Arrange / Act
        SchemaValidationPassedEvent evt = new("cu1", Guid.NewGuid(), "/tmp/out.json", Guid.NewGuid());

        // Assert
        evt.OriginalBlobName.Should().Be(string.Empty);
    }

    [Fact]
    public void SchemaValidationFailedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string[] violations = ["Field 'MemberId' is required", "Field 'Email' has invalid format"];
        Guid correlationId = Guid.NewGuid();

        // Act
        SchemaValidationFailedEvent evt = new(cuId, batchId, violations, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.Violations.Should().BeEquivalentTo(violations);
        evt.CorrelationId.Should().Be(correlationId);
    }

    [Fact]
    public void BusinessRuleValidationPassedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string resultFilePath = "/tmp/output.json";
        string validationFilePath = "/tmp/validation.json";
        string[] warnings = ["Some members have missing phone numbers"];
        Guid correlationId = Guid.NewGuid();
        string originalBlobName = "members.csv";

        // Act
        BusinessRuleValidationPassedEvent evt = new(cuId, batchId, resultFilePath, validationFilePath, warnings, correlationId, originalBlobName);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.ResultFilePath.Should().Be(resultFilePath);
        evt.ValidationFilePath.Should().Be(validationFilePath);
        evt.Warnings.Should().BeEquivalentTo(warnings);
        evt.CorrelationId.Should().Be(correlationId);
        evt.OriginalBlobName.Should().Be(originalBlobName);
    }

    [Fact]
    public void BusinessRuleValidationPassedEvent_OriginalBlobName_DefaultIsEmpty()
    {
        // Arrange / Act
        BusinessRuleValidationPassedEvent evt = new("cu1", Guid.NewGuid(), "/tmp/out.json", "/tmp/val.json", [], Guid.NewGuid());

        // Assert
        evt.OriginalBlobName.Should().Be(string.Empty);
    }

    [Fact]
    public void BusinessRuleValidationFailedEvent_Constructor_SetsAllProperties()
    {
        // Arrange
        string cuId = "CreditUnionA";
        Guid batchId = Guid.NewGuid();
        string[] failures = ["LoanBalance cannot be negative", "SSN last four must be 4 digits"];
        Guid correlationId = Guid.NewGuid();

        // Act
        BusinessRuleValidationFailedEvent evt = new(cuId, batchId, failures, correlationId);

        // Assert
        evt.CuId.Should().Be(cuId);
        evt.BatchId.Should().Be(batchId);
        evt.Failures.Should().BeEquivalentTo(failures);
        evt.CorrelationId.Should().Be(correlationId);
    }
}
