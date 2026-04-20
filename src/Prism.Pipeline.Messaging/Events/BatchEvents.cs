namespace Prism.Pipeline.Messaging.Events;

/// <summary>Emitted when a new ingestion batch is opened for a credit union's source file.</summary>
public sealed record BatchOpenedEvent(
    string CuId,
    Guid BatchId,
    DateTimeOffset OpenedAt,
    Guid CorrelationId);

/// <summary>Emitted when an ingestion batch completes processing, whether fully successful or partially failed.</summary>
public sealed record BatchClosedEvent(
    string CuId,
    Guid BatchId,
    int MembersProcessed,
    int MembersFailed,
    Guid CorrelationId);

/// <summary>Emitted when an ingestion batch is aborted because errors exceeded an acceptable threshold or a non-recoverable failure occurred.</summary>
public sealed record BatchAbortedEvent(
    string CuId,
    Guid BatchId,
    string Reason,
    int ErrorCount,
    Guid CorrelationId);
