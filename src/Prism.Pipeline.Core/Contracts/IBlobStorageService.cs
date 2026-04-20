namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Abstracts Azure Blob Storage operations used by the pipeline runner.
/// </summary>
public interface IBlobStorageService
{
    /// <summary>
    /// Lists all blob names whose path begins with <paramref name="prefix"/>.
    /// For example, prefix "CREDIT_UNION_A/" returns blobs like "CREDIT_UNION_A/members.csv".
    /// </summary>
    Task<IReadOnlyList<string>> ListBlobsAsync(
        string prefix,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the blob to a local temporary file and returns its path.
    /// The caller is responsible for deleting the temp file after use.
    /// The temp filename preserves the original file extension so that
    /// FileReaderFactory can resolve the correct reader.
    /// </summary>
    Task<string> DownloadToTempFileAsync(
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a processed blob from its current location to an "archive/" prefix.
    /// E.g. "CCCU/loans.csv" → "archive/CCCU/loans.csv".
    /// </summary>
    Task ArchiveBlobAsync(
        string blobName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a local file to the blob container at the given <paramref name="blobName"/> path.
    /// </summary>
    Task UploadAsync(
        string blobName,
        string localFilePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a blob from the container. Does nothing if the blob does not exist.
    /// </summary>
    Task DeleteBlobAsync(
        string blobName,
        CancellationToken cancellationToken = default);
}
