namespace Prism.Pipeline.Messaging.Events;

/// <summary>Emitted when the transformed output for a batch passes structural schema validation and is cleared to proceed.</summary>
public sealed record SchemaValidationPassedEvent(
    string CuId,
    Guid BatchId,
    string ResultFilePath,
    Guid CorrelationId,
    string OriginalBlobName = "");

/// <summary>Emitted when the transformed output for a batch fails structural schema validation; the batch will not proceed.</summary>
public sealed record SchemaValidationFailedEvent(
    string CuId,
    Guid BatchId,
    string[] Violations,
    Guid CorrelationId);

/// <summary>Emitted when a batch passes all business rule checks and is cleared to proceed to publishing.</summary>
public sealed record BusinessRuleValidationPassedEvent(
    string CuId,
    Guid BatchId,
    string ResultFilePath,
    string ValidationFilePath,
    string[] Warnings,
    Guid CorrelationId,
    string OriginalBlobName = "");

/// <summary>Emitted when a batch fails one or more mandatory business rule checks; the batch will not proceed to publishing.</summary>
public sealed record BusinessRuleValidationFailedEvent(
    string CuId,
    Guid BatchId,
    string[] Failures,
    Guid CorrelationId);
