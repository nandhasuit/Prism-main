using Prism.Pipeline.Core.Models.Canonical;

namespace Prism.Pipeline.Core.Models;

/// <summary>
/// Result returned by <see cref="Contracts.IPipeline.ProcessFileAsync"/>.
/// Contains successfully mapped records and any per-row validation errors.
/// </summary>
public sealed class PipelineResult
{
    public string CreditUnionId { get; init; } = string.Empty;
    public string SourceFilePath { get; init; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; init; } = DateTimeOffset.UtcNow;

    public IReadOnlyList<MemberRecord> Records { get; init; } = [];
    public IReadOnlyList<PipelineError> Errors { get; init; } = [];

    public bool IsSuccess => Errors.Count == 0;
    public int TotalRows => Records.Count + Errors.Count;

    public static PipelineResult Success(
        string creditUnionId,
        string filePath,
        IReadOnlyList<MemberRecord> records) =>
        new()
        {
            CreditUnionId = creditUnionId,
            SourceFilePath = filePath,
            Records = records
        };

    public static PipelineResult Partial(
        string creditUnionId,
        string filePath,
        IReadOnlyList<MemberRecord> records,
        IReadOnlyList<PipelineError> errors) =>
        new()
        {
            CreditUnionId = creditUnionId,
            SourceFilePath = filePath,
            Records = records,
            Errors = errors
        };

    public static PipelineResult Failure(
        string creditUnionId,
        string filePath,
        IReadOnlyList<PipelineError> errors) =>
        new()
        {
            CreditUnionId = creditUnionId,
            SourceFilePath = filePath,
            Errors = errors
        };
}
