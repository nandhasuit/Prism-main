using Microsoft.Extensions.Logging;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.Core.Readers;
using Prism.Pipeline.Core.Utilities;

namespace Prism.Pipeline.Core.Pipelines;

/// <summary>
/// Base class for all credit union pipelines.
/// Handles the read → map pipeline, error collection, and logging.
/// Concrete pipelines only need to implement <see cref="MapRecord"/>.
/// Shared parsing helpers live in <see cref="PipelineParsingHelpers"/>.
/// </summary>
public abstract class PipelineBase : IPipeline
{
    private readonly FileReaderFactory readerFactory;
    private readonly ILogger logger;

    protected PipelineBase(FileReaderFactory readerFactory, ILogger logger)
    {
        this.readerFactory = readerFactory;
        this.logger = logger;
    }

    /// <inheritdoc />
    public abstract string CreditUnionId { get; }

    /// <inheritdoc />
    public async Task<PipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Pipeline [{CreditUnionId}] starting processing of file: {FilePath}",
            CreditUnionId, filePath);

        IFileReader reader = readerFactory.GetReader(filePath);
        IReadOnlyList<IReadOnlyDictionary<string, string>> rawRows = await reader.ReadAsync(filePath, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Pipeline [{CreditUnionId}] read {RowCount} rows from {FilePath}",
            CreditUnionId, rawRows.Count, filePath);

        List<MemberRecord> records = new List<MemberRecord>();
        List<PipelineError> errors = new List<PipelineError>();

        for (int i = 0; i < rawRows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                MemberRecord mapped = MapRecord(rawRows[i], i);
                records.Add(mapped);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Pipeline [{CreditUnionId}] failed to map row {RowIndex} in {FilePath}",
                    CreditUnionId, i, filePath);

                errors.Add(new PipelineError
                {
                    RowIndex = i,
                    Message = ex.Message,
                    Severity = ErrorSeverity.Error
                });
            }
        }

        PipelineResult result = errors.Count == 0
            ? PipelineResult.Success(CreditUnionId, filePath, records)
            : PipelineResult.Partial(CreditUnionId, filePath, records, errors);

        logger.LogInformation(
            "Pipeline [{CreditUnionId}] finished: {SuccessCount} mapped, {ErrorCount} errors",
            CreditUnionId, records.Count, errors.Count);

        return result;
    }

    /// <summary>
    /// Maps a single raw row (field dictionary) to a canonical <see cref="MemberRecord"/>.
    /// Throw any exception to flag the row as an error; it will be captured and reported.
    /// </summary>
    /// <param name="rawRow">Case-insensitive field dictionary from the file reader.</param>
    /// <param name="rowIndex">Zero-based row index for error reporting.</param>
    protected abstract MemberRecord MapRecord(
        IReadOnlyDictionary<string, string> rawRow,
        int rowIndex);

    /// <summary>Reads a required field; throws if missing or empty.</summary>
    protected static string RequireField(
        IReadOnlyDictionary<string, string> row,
        string fieldName)
    {
        if (row.TryGetValue(fieldName, out string? value) && !string.IsNullOrWhiteSpace(value))
            return value.Trim();

        throw new InvalidOperationException($"Required field '{fieldName}' is missing or empty.");
    }

    /// <summary>Reads an optional field; returns null if absent or blank.</summary>
    protected static string? OptionalField(
        IReadOnlyDictionary<string, string> row,
        string fieldName)
    {
        return row.TryGetValue(fieldName, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;
    }

    // Convenience wrappers so subclasses don't need to import PipelineParsingHelpers directly.
    protected static DateOnly? ParseDate(string? value, params string[] formats) =>
        PipelineParsingHelpers.ParseDate(value, formats);

    protected static long? ParseDollarsToCents(string? value) =>
        PipelineParsingHelpers.ParseDollarsToCents(value);
}
