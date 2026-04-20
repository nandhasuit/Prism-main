namespace Prism.Pipeline.Core.Models;

/// <summary>Represents a row-level or field-level error encountered during adaptation.</summary>
public sealed record PipelineError
{
    /// <summary>Zero-based row index in the source file.</summary>
    public int RowIndex { get; init; }

    /// <summary>Field/column name where the error occurred, if applicable.</summary>
    public string? FieldName { get; init; }

    public required string Message { get; init; }

    public ErrorSeverity Severity { get; init; } = ErrorSeverity.Error;

    /// <summary>The raw field value that caused the error, for diagnostics.</summary>
    public string? RawValue { get; init; }
}

public enum ErrorSeverity
{
    None = 0,
    Warning,
    Error
}
