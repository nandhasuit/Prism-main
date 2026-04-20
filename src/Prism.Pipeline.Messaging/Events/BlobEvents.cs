namespace Prism.Pipeline.Messaging.Events;

/// <summary>Emitted when a new blob is discovered in the credit union's source container prefix during a listing pass.</summary>
public sealed record BlobDiscoveredEvent(
    string CuId,
    string BlobUri,
    string FileName,
    DateTimeOffset DiscoveredAt,
    Guid CorrelationId);

/// <summary>Emitted when a blob has been successfully downloaded to a local temp file and is ready for processing.</summary>
public sealed record BlobDownloadCompletedEvent(
    string CuId,
    string TempFilePath,
    string FileExtension,
    Guid CorrelationId,
    string OriginalBlobName = "");

/// <summary>Emitted when a blob download attempt fails.</summary>
public sealed record BlobDownloadFailedEvent(
    string CuId,
    string BlobUri,
    string ErrorMessage,
    int AttemptNumber,
    Guid CorrelationId);
