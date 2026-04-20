using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.DELTA_CU.Configuration;
using Prism.Pipeline.DELTA_CU.Mappers;
using Prism.Pipeline.DELTA_CU.Models;
using static Prism.Pipeline.Core.Models.Canonical.OnboardingStatus;
using static Prism.Pipeline.Core.Models.Canonical.SourceFileFormat;

namespace Prism.Pipeline.DELTA_CU;

/// <summary>
/// Canonical pipeline for Delta Community Credit Union (DELTA_CU).
/// Consumes a Jack Henry Symitar SymXchange full-snapshot JSON export.
/// One file contains all members with nested shares (accounts), loans, and transactions.
/// </summary>
/// <remarks>
/// IMPORTANT: The export_metadata.cu_id field contains stale test data ("ALPHA-CU-001").
/// All canonical entities use the hard-coded <see cref="Id"/> constant — never the metadata value.
/// </remarks>
public sealed class DeltaCuPipeline : ICanonicalPipeline
{
    public static readonly string Id = "DELTA_CU";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly DeltaCuOptions _options;
    private readonly ILogger<DeltaCuPipeline> _logger;
    private readonly IFileStreamProvider _fileStreamProvider;

    public DeltaCuPipeline(
        IOptions<DeltaCuOptions> options,
        ILogger<DeltaCuPipeline> logger,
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
        SymxchangeExport export = await JsonSerializer.DeserializeAsync<SymxchangeExport>(
            stream, JsonOptions, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"File '{filePath}' deserialized to null.");

        // CreditUnionId is always the hard-coded Id constant.
        // export.ExportMetadata.CuId ("ALPHA-CU-001") is stale test data and must not be used.
        string cuId       = CreditUnionId;
        string batchId    = Guid.NewGuid().ToString();
        string sourceFile = Path.GetFileName(filePath);
        DateOnly today    = DateOnly.FromDateTime(DateTime.UtcNow);

        _logger.LogInformation(
            "Pipeline [{CreditUnionId}] deserialized {Count} members from {File}",
            CreditUnionId, export.Members.Count, sourceFile);

        // ── Map each member ───────────────────────────────────────────────────
        List<CuMember>      members      = new();
        List<CuAccount>     accounts     = new();
        List<CuLoan>        loans        = new();
        List<CuTransaction> transactions = new();
        List<CuJointOwner>  jointOwners  = new();
        List<PipelineError>  errors       = new();

        for (int i = 0; i < export.Members.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SymxchangeMember src = export.Members[i];

            try
            {
                // Member — primary name (Type == 0)
                members.Add(DeltaCuMemberMapper.Map(src, cuId, batchId, sourceFile));

                // Shares → Accounts + Transactions
                foreach (SymxchangeShare share in src.Shares)
                {
                    string accountId = DeltaCuAccountMapper.BuildAccountId(cuId, src.AccountNumber, share.Id);
                    accounts.Add(DeltaCuAccountMapper.Map(share, cuId, src.AccountNumber, batchId, sourceFile));

                    for (int t = 0; t < share.Transactions.Count; t++)
                    {
                        transactions.Add(DeltaCuTransactionMapper.Map(
                            share.Transactions[t], cuId, accountId, src.AccountNumber, t, batchId, sourceFile));
                    }
                }

                // Loans
                foreach (SymxchangeLoan loan in src.Loans)
                    loans.Add(DeltaCuLoanMapper.Map(loan, cuId, src.AccountNumber, batchId, sourceFile));

                // Joint owners — Names where Type == 1.
                // One CuJointOwner record is created per (joint name, share) pair.
                IEnumerable<SymxchangeName> jointNames = src.Names.Where(n => n.Type == 1);
                foreach (SymxchangeName jointName in jointNames)
                {
                    // Joint member ID is derived from the Name Locator since SymXchange does not
                    // expose a separate account number for joint owners in this export.
                    string jointMemberId = $"{src.AccountNumber}-JO{jointName.Locator}";

                    foreach (SymxchangeShare share in src.Shares)
                    {
                        jointOwners.Add(new CuJointOwner
                        {
                            CuId             = cuId,
                            PrimaryMemberId  = src.AccountNumber,
                            JointMemberId    = jointMemberId,
                            AccountId        = DeltaCuAccountMapper.BuildAccountId(cuId, src.AccountNumber, share.Id),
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
            CuName            = "Delta Community Credit Union",
            CoreBankingSystem = "SymXchange",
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
