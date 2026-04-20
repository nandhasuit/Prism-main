namespace Prism.Pipeline.Core.IO;

/// <summary>
/// Default <see cref="Contracts.IFileStreamProvider"/> that delegates to the physical file system.
/// Swap this for a test double to eliminate I/O in unit tests.
/// </summary>
public sealed class PhysicalFileStreamProvider : Contracts.IFileStreamProvider
{
    /// <inheritdoc />
    public Stream OpenRead(string path) => File.OpenRead(path);
}
