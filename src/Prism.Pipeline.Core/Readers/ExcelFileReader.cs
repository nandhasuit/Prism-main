using Prism.Pipeline.Core.Readers.Base;

namespace Prism.Pipeline.Core.Readers;

/// <summary>
/// Placeholder Excel reader. Requires the EPPlus NuGet package to be added
/// (add <c>PackageReference Include="EPPlus" Version="7.4.3" /></c> to Core.csproj).
///
/// Once EPPlus is available, replace the body of <see cref="ReadCoreAsync"/> with
/// the EPPlus-based implementation from the project wiki / PR template.
/// </summary>
public sealed class ExcelFileReader : FileReaderBase
{
    public override IReadOnlyList<string> SupportedExtensions { get; } = [".xlsx", ".xls"];

    /// <summary>Optional: specify a worksheet name. Defaults to the first sheet if null.</summary>
    public string? WorksheetName { get; init; }

    protected override Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadCoreAsync(
        string filePath,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException(
            $"Excel file reading requires the EPPlus NuGet package. " +
            $"Add <PackageReference Include=\"EPPlus\" Version=\"7.4.3\" /> to Prism.Pipeline.Core.csproj " +
            $"and implement ReadCoreAsync. File: {filePath}");
    }
}
