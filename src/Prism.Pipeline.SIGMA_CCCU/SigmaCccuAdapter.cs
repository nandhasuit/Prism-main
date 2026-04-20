using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.AlphaCccu;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.SIGMA_CCCU.Configuration;

namespace Prism.Pipeline.SIGMA_CCCU;

/// <summary>
/// Canonical pipeline for Sigma Community Credit Union (DNA Fiserv XLSX).
/// Uses the same six-sheet XLSX format and business logic as ALPHA_CCCU.
/// Delegates all file reading and mapping to <see cref="AlphaCccuPipeline"/>, then rewrites
/// the CU identity on every canonical entity. No mapper code is duplicated.
/// </summary>
public sealed class SigmaCccuPipeline : ICanonicalPipeline
{
    public static readonly string Id = "SIGMA_CCCU";
    public string CreditUnionId => Id;

    private readonly AlphaCccuPipeline _inner;
    private readonly ILogger<SigmaCccuPipeline> _logger;

    public SigmaCccuPipeline(
        IOptions<SigmaCccuOptions> options,           // own options — reserved for future per-CU overrides
        IOptions<AlphaCccuOptions> innerOptions,      // source pipeline options — required to construct AlphaCccuPipeline
        ILogger<SigmaCccuPipeline> logger,
        ILogger<AlphaCccuPipeline> innerLogger)
    {
        // options is reserved for future per-CU overrides (e.g. sheet-name alias, column remapping).
        // It is intentionally not used in this initial implementation.
        _logger = logger;
        _inner  = new AlphaCccuPipeline(innerOptions, innerLogger);
    }

    public async Task<CanonicalPipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] delegating processing to {InnerPipeline} for file {FilePath}",
            Id, nameof(AlphaCccuPipeline), filePath);

        CanonicalPipelineResult sourceResult =
            await _inner.ProcessFileAsync(filePath, cancellationToken).ConfigureAwait(false);

        return RewriteCuId(sourceResult);
    }

    // ── CU identity rewrite ────────────────────────────────────────────────────

    private static CanonicalPipelineResult RewriteCuId(CanonicalPipelineResult src)
    {
        // All canonical types are sealed records — 'with' expressions are allocation-efficient.
        IReadOnlyList<CuMember> members =
            src.Members.Select(m => m with { CuId = Id }).ToList();

        IReadOnlyList<CuAccount> accounts =
            src.Accounts.Select(a => a with { CuId = Id }).ToList();

        IReadOnlyList<CuLoan> loans =
            src.Loans.Select(l => l with { CuId = Id }).ToList();

        IReadOnlyList<CuTransaction> transactions =
            src.Transactions.Select(t => t with { CuId = Id }).ToList();

        IReadOnlyList<CuJointOwner> jointOwners =
            src.JointOwners.Select(j => j with { CuId = Id }).ToList();

        IngestionBatch batch = src.Batch with { CuId = Id };

        CuRegistry registry = new CuRegistry
        {
            CuId              = Id,
            CuName            = "Sigma Community Credit Union",
            CoreBankingSystem = "DNA (Fiserv)",
            SourceFileFormat  = SourceFileFormat.Xlsx,
            SourceBlobPath    = $"{Id}/",
            OnboardingStatus  = OnboardingStatus.Active,
            UpdatedAt         = DateTime.UtcNow,
        };

        return src.Errors.Count == 0
            ? CanonicalPipelineResult.Success(
                Id, src.SourceFilePath,
                members, accounts, loans, transactions, jointOwners,
                batch, registry)
            : CanonicalPipelineResult.Partial(
                Id, src.SourceFilePath,
                members, accounts, loans, transactions, jointOwners,
                batch, registry, src.Errors);
    }
}
