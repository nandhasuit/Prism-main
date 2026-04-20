namespace Prism.Pipeline.Messaging.Events;

/// <summary>
/// Emitted when a pipeline stage encounters an unrecoverable exception and routes the message to the DLQ.
/// Carries enough context for operators to diagnose the root cause and replay the original message manually.
/// </summary>
public sealed record StageFailedEvent(
    string CuId,
    string StageName,
    string OriginalTopic,
    string Reason,
    string OriginalPayload,
    Guid CorrelationId,
    DateTimeOffset Timestamp);
