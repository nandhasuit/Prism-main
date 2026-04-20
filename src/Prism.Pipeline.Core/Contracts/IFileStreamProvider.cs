namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Abstracts access to file streams, enabling pipelines to be tested
/// without touching the physical file system (Dependency Inversion Principle).
/// </summary>
public interface IFileStreamProvider
{
    /// <summary>Opens a read-only stream for the given file path.</summary>
    Stream OpenRead(string path);
}
