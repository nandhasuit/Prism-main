namespace Prism.Pipeline.Core.Contracts;

/// <summary>
/// Reads a file from disk and returns its raw content as a collection of
/// string-keyed dictionaries (one entry per row/record).
/// </summary>
public interface IFileReader
{
    /// <summary>File extensions this reader handles (e.g. ".csv", ".CSV").</summary>
    IReadOnlyList<string> SupportedExtensions { get; }

    /// <summary>
    /// Reads all records from <paramref name="filePath"/> and returns them
    /// as an ordered, enumerable sequence of field maps.
    /// </summary>
    Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadAsync(
        string filePath,
        CancellationToken cancellationToken = default);
}
