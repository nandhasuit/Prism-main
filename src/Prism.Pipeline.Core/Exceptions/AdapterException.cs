namespace Prism.Pipeline.Core.Exceptions;

/// <summary>
/// Thrown when a credit union pipeline encounters an unrecoverable processing error.
/// Row-level errors are captured in <see cref="Models.PipelineResult.Errors"/> instead.
/// </summary>
public sealed class PipelineException : Exception
{
    public string CreditUnionId { get; }
    public string? FilePath { get; }

    public PipelineException(string creditUnionId, string? filePath, string message, Exception? inner = null)
        : base(message, inner)
    {
        CreditUnionId = creditUnionId;
        FilePath = filePath;
    }
}
