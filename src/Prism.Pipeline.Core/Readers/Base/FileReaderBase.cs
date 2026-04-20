using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Exceptions;

namespace Prism.Pipeline.Core.Readers.Base;

/// <summary>
/// Provides common validation (file exists, extension guard) for all file readers.
/// </summary>
public abstract class FileReaderBase : IFileReader
{
    public abstract IReadOnlyList<string> SupportedExtensions { get; }

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Source file not found: {filePath}", filePath);

        string extension = Path.GetExtension(filePath);
        if (!SupportedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new UnsupportedFileFormatException(extension, SupportedExtensions);

        return await ReadCoreAsync(filePath, cancellationToken).ConfigureAwait(false);
    }

    protected abstract Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadCoreAsync(
        string filePath,
        CancellationToken cancellationToken);
}
