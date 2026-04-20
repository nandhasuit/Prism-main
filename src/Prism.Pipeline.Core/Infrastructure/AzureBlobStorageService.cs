using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;

namespace Prism.Pipeline.Core.Infrastructure;

/// <summary>
/// Azure Blob Storage implementation of <see cref="IBlobStorageService"/>.
/// Supports both connection-string auth (dev/CI) and Managed Identity (production).
/// </summary>
public sealed class AzureBlobStorageService : IBlobStorageService
{
    private readonly BlobContainerClient container;
    private readonly BlobStorageOptions options;
    private readonly ILogger<AzureBlobStorageService> logger;

    public AzureBlobStorageService(
        IOptions<BlobStorageOptions> options,
        ILogger<AzureBlobStorageService> logger)
    {
        this.options = options.Value;
        this.logger = logger;

        container = !string.IsNullOrWhiteSpace(this.options.ConnectionString)
            ? new BlobContainerClient(this.options.ConnectionString, this.options.ContainerName)
            : new BlobContainerClient(new Uri($"{this.options.AccountUri}/{this.options.ContainerName}"),
                                      new DefaultAzureCredential());
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListBlobsAsync(
        string prefix,
        CancellationToken cancellationToken = default)
    {
        List<string> names = [];

        await foreach (BlobItem blob in container.GetBlobsAsync(prefix: prefix, cancellationToken: cancellationToken))
            names.Add(blob.Name);

        logger.LogDebug("Listed {Count} blob(s) under prefix '{Prefix}'", names.Count, prefix);
        return names;
    }

    /// <inheritdoc />
    public async Task<string> DownloadToTempFileAsync(
        string blobName,
        CancellationToken cancellationToken = default)
    {
        // Preserve original extension so FileReaderFactory picks the correct reader
        string extension = Path.GetExtension(blobName);
        string tempPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}{extension}");

        BlobClient blobClient = container.GetBlobClient(blobName);
        await blobClient.DownloadToAsync(tempPath, cancellationToken).ConfigureAwait(false);

        logger.LogDebug("Downloaded blob '{BlobName}' → temp file '{TempPath}'", blobName, tempPath);
        return tempPath;
    }

    /// <inheritdoc />
    public async Task ArchiveBlobAsync(
        string blobName,
        CancellationToken cancellationToken = default)
    {
        string archiveName = $"archive/{blobName}";
        BlobClient sourceBlob  = container.GetBlobClient(blobName);
        BlobClient destBlob    = container.GetBlobClient(archiveName);

        // Server-side copy then delete — no data downloaded locally
        CopyFromUriOperation copyOperation = await destBlob.StartCopyFromUriAsync(sourceBlob.Uri, cancellationToken: cancellationToken).ConfigureAwait(false);
        await copyOperation.WaitForCompletionAsync(cancellationToken).ConfigureAwait(false);
        await sourceBlob.DeleteIfExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        logger.LogDebug("Archived blob '{BlobName}' → '{ArchiveName}'", blobName, archiveName);
    }

    /// <inheritdoc />
    public async Task UploadAsync(
        string blobName,
        string localFilePath,
        CancellationToken cancellationToken = default)
    {
        BlobClient blobClient = container.GetBlobClient(blobName);
        await using FileStream stream = File.OpenRead(localFilePath);
        await blobClient.UploadAsync(stream, overwrite: true, cancellationToken).ConfigureAwait(false);
        logger.LogDebug("Uploaded '{LocalFile}' → blob '{BlobName}'", localFilePath, blobName);
    }

    /// <inheritdoc />
    public async Task DeleteBlobAsync(
        string blobName,
        CancellationToken cancellationToken = default)
    {
        BlobClient blobClient = container.GetBlobClient(blobName);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        logger.LogDebug("Deleted blob '{BlobName}'", blobName);
    }
}
