using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Exceptions;

namespace Prism.Pipeline.Core.Readers;

/// <summary>
/// Resolves the correct <see cref="IFileReader"/> for a given file extension.
/// Readers are registered via DI and injected here; new format support
/// requires only adding a new <see cref="IFileReader"/> registration.
/// </summary>
public sealed class FileReaderFactory
{
    private readonly IReadOnlyDictionary<string, IFileReader> readerMap;

    public FileReaderFactory(IEnumerable<IFileReader> readers)
    {
        Dictionary<string, IFileReader> map = new Dictionary<string, IFileReader>(StringComparer.OrdinalIgnoreCase);

        foreach (IFileReader reader in readers)
        {
            foreach (string ext in reader.SupportedExtensions)
            {
                // Last-registered wins if two readers claim the same extension
                map[ext] = reader;
            }
        }

        readerMap = map;
    }

    /// <summary>Returns the reader for the given file, based on its extension.</summary>
    /// <exception cref="UnsupportedFileFormatException">
    /// Thrown when no reader is registered for the file's extension.
    /// </exception>
    public IFileReader GetReader(string filePath)
    {
        string extension = Path.GetExtension(filePath);

        return readerMap.TryGetValue(extension, out IFileReader? reader)
            ? reader
            : throw new UnsupportedFileFormatException(extension, readerMap.Keys);
    }

    /// <summary>Returns true if a reader is registered for the given extension.</summary>
    public bool IsSupported(string extension) =>
        readerMap.ContainsKey(extension);
}
