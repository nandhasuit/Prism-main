namespace Prism.Pipeline.Core.Exceptions;

/// <summary>
/// Thrown when a file's extension is not handled by any registered <see cref="Contracts.IFileReader"/>.
/// </summary>
public sealed class UnsupportedFileFormatException : Exception
{
    public string Extension { get; }
    public IEnumerable<string> SupportedExtensions { get; }

    public UnsupportedFileFormatException(string extension, IEnumerable<string> supportedExtensions)
        : base($"No reader registered for file extension '{extension}'. Supported: {string.Join(", ", supportedExtensions)}")
    {
        Extension = extension;
        SupportedExtensions = supportedExtensions;
    }
}
