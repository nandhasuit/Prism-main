namespace Prism.Pipeline.Messaging.Events;

/// <summary>Emitted when all records in a batch have been successfully persisted to the target store.</summary>
public sealed record PublishCompletedEvent(
    string CuId,
    Guid BatchId,
    int RecordsPersisted,
    Guid CorrelationId);

/// <summary>Emitted when an attempt to persist a batch's records to the target store fails.</summary>
public sealed record PublishFailedEvent(
    string CuId,
    Guid BatchId,
    string ErrorMessage,
    Guid CorrelationId);
