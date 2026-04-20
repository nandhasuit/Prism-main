namespace Prism.Pipeline.Messaging.Events;

/// <summary>Emitted when all member records in a batch have been successfully transformed into the canonical schema.</summary>
public sealed record TransformCompletedEvent(
    string CuId,
    Guid BatchId,
    int MemberCount,
    int ErrorCount,
    string ResultFilePath,
    Guid CorrelationId,
    string OriginalBlobName = "");

/// <summary>Emitted when transformation of an individual member record fails; the remainder of the batch continues.</summary>
public sealed record MemberTransformFailedEvent(
    string CuId,
    Guid BatchId,
    string MemberNumber,
    string ErrorMessage,
    Guid CorrelationId);
