using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.OmegaFcu.Configuration;
using Prism.Pipeline.OmegaFcu.Mappers;
using Prism.Pipeline.OmegaFcu.Models;
using static Prism.Pipeline.Core.Models.Canonical.OnboardingStatus;
using static Prism.Pipeline.Core.Models.Canonical.SourceFileFormat;

namespace Prism.Pipeline.OmegaFcu;

/// <summary>
/// Canonical pipeline for Omega Federal Credit Union.
/// Reads the Jack Henry Symitar SymXchange full-snapshot JSON export:
/// a single file with root keys <c>export_metadata</c> and <c>members[]</c>.
/// Each member contains nested <c>Names[]</c>, <c>Shares[]</c>, <c>Loans[]</c>,
/// and <c>Shares[].Transactions[]</c>.
/// </summary>
public sealed class OmegaFcuPipeline : ICanonicalPipeline
{
    public static readonly string Id = "OMEGA_FCU";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly OmegaFcuOptions _options;
    private readonly ILogger<OmegaFcuPipeline> _logger;
    private readonly IFileStreamProvider _fileStreamProvider;

    public OmegaFcuPipeline(
        IOptions<OmegaFcuOptions> options,
        ILogger<OmegaFcuPipeline> logger,
        IFileStreamProvider fileStreamProvider)
    {
        _options            = options.Value;
        _logger             = logger;
        _fileStreamProvider = fileStreamProvider;
    }

    public string CreditUnionId => Id;

    public async Task<CanonicalPipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] starting processing of file: {FilePath}",
            CreditUnionId, filePath);

        // ── Deserialize ───────────────────────────────────────────────────────
        await using Stream stream = _fileStreamProvider.OpenRead(filePath);
        OmegaExport export = await JsonSerializer.DeserializeAsync<OmegaExport>(
            stream, JsonOptions, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"File '{filePath}' deserialized to null.");

        string cuId       = CreditUnionId;
        string batchId    = Guid.NewGuid().ToString();
        string sourceFile = Path.GetFileName(filePath);
        DateOnly today    = DateOnly.FromDateTime(DateTime.UtcNow);

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] deserialized {Count} members from {File}",
            CreditUnionId, export.Members.Count, sourceFile);

        // ── Map each member ───────────────────────────────────────────────────
        List<CuMember>      members      = [];
        List<CuAccount>     accounts     = [];
        List<CuLoan>        loans        = [];
        List<CuTransaction> transactions = [];
        List<CuJointOwner>  jointOwners  = [];
        List<PipelineError>  errors       = [];

        for (int i = 0; i < export.Members.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OmegaMember src = export.Members[i];

            try
            {
                // Member
                members.Add(OmegaFcuMemberMapper.Map(src, cuId, batchId, sourceFile));

                // Accounts + Transactions
                foreach (OmegaShare share in src.Shares)
                {
                    string accountId = OmegaFcuAccountMapper.BuildAccountId(cuId, src.AccountNumber, share.Id);
                    accounts.Add(OmegaFcuAccountMapper.Map(share, cuId, src.AccountNumber, batchId, sourceFile));

                    for (int t = 0; t < share.Transactions.Count; t++)
                    {
                        transactions.Add(OmegaFcuTransactionMapper.Map(
                            share.Transactions[t], cuId, accountId, src.AccountNumber,
                            t, batchId, sourceFile));
                    }
                }

                // Loans
                foreach (OmegaLoan loan in src.Loans)
                    loans.Add(OmegaFcuLoanMapper.Map(loan, cuId, src.AccountNumber, batchId, sourceFile));

                // Joint owners — one record per (primary, joint name, account)
                // Names with Type == 1 are joint owners on the primary member's accounts
                IEnumerable<OmegaName> jointNames = src.Names.Where(n => n.Type == 1);
                foreach (OmegaName jointName in jointNames)
                {
                    // Joint member ID is derived from the joint name's Locator as a stable identifier
                    string jointMemberId = $"{src.AccountNumber}-JO-{jointName.Locator}";
                    foreach (OmegaShare share in src.Shares)
                    {
                        jointOwners.Add(new CuJointOwner
                        {
                            CuId             = cuId,
                            PrimaryMemberId  = src.AccountNumber,
                            JointMemberId    = jointMemberId,
                            AccountId        = OmegaFcuAccountMapper.BuildAccountId(cuId, src.AccountNumber, share.Id),
                            RelationshipType = JointRelationshipType.Other,
                            EffectiveDate    = today,
                            IngestionBatchId = batchId
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Pipeline [{CreditUnionId}] failed to map member at index {Index} (AccountNumber={AccountNumber})",
                    CreditUnionId, i, src.AccountNumber);

                errors.Add(new PipelineError
                {
                    RowIndex  = i,
                    FieldName = nameof(src.AccountNumber),
                    Message   = ex.Message,
                    RawValue  = src.AccountNumber,
                    Severity  = ErrorSeverity.Error
                });
            }
        }

        // ── Build IngestionBatch ──────────────────────────────────────────────
        IngestionBatch batch = new IngestionBatch
        {
            IngestionBatchId = batchId,
            CuId             = cuId,
            RunType          = BatchRunType.Bau,
            SourceFilePath   = sourceFile,
            Status           = errors.Count == 0 ? BatchStatus.Succeeded : BatchStatus.Failed,
            RowsRead         = export.Members.Count,
            RowsLoaded       = members.Count,
            RowsFailed       = errors.Count,
            StartedAt        = DateTime.UtcNow,
            CompletedAt      = DateTime.UtcNow
        };

        // ── Build CuRegistry entry ────────────────────────────────────────────
        CuRegistry registry = new CuRegistry
        {
            CuId              = cuId,
            CuName            = "Omega Federal Credit Union",
            CoreBankingSystem = "Jack Henry Symitar SymXchange",
            SourceFileFormat  = Json,
            SourceBlobPath    = $"{CreditUnionId}/",
            OnboardingStatus  = Active,
            UpdatedAt         = DateTime.UtcNow
        };

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] finished: {Members} members, {Accounts} accounts, " +
            "{Loans} loans, {Txns} transactions, {JOs} joint owners, {Errors} errors",
            CreditUnionId, members.Count, accounts.Count,
            loans.Count, transactions.Count, jointOwners.Count, errors.Count);

        return errors.Count == 0
            ? CanonicalPipelineResult.Success(CreditUnionId, filePath,
                members, accounts, loans, transactions, jointOwners, batch, registry)
            : CanonicalPipelineResult.Partial(CreditUnionId, filePath,
                members, accounts, loans, transactions, jointOwners, batch, registry, errors);
    }
}
