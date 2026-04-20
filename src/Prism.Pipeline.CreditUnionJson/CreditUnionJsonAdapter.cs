using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using static Prism.Pipeline.Core.Models.Canonical.OnboardingStatus;
using static Prism.Pipeline.Core.Models.Canonical.SourceFileFormat;
using Prism.Pipeline.CreditUnionJson.Configuration;
using Prism.Pipeline.CreditUnionJson.Mappers;
using Prism.Pipeline.CreditUnionJson.Models;

namespace Prism.Pipeline.CreditUnionJson;

/// <summary>
/// Pipeline for the Corelation Keystone full-snapshot JSON export format.
/// One file contains all members with nested accounts, loans, and transactions.
/// Implements <see cref="ICanonicalPipeline"/> — maps directly to the rich canonical schema.
/// </summary>
public sealed class CreditUnionJsonPipeline : ICanonicalPipeline
{
    public static readonly string Id = "CreditUnionJson";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly CreditUnionJsonOptions options;
    private readonly ILogger<CreditUnionJsonPipeline> logger;
    private readonly IFileStreamProvider fileStreamProvider;

    public CreditUnionJsonPipeline(
        IOptions<CreditUnionJsonOptions> options,
        ILogger<CreditUnionJsonPipeline> logger,
        IFileStreamProvider fileStreamProvider)
    {
        this.options            = options.Value;
        this.logger             = logger;
        this.fileStreamProvider = fileStreamProvider;
    }

    public string CreditUnionId => Id;

    public async Task<CanonicalPipelineResult> ProcessFileAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Pipeline [{CreditUnionId}] starting processing of file: {FilePath}",
            CreditUnionId, filePath);

        // ── Deserialize ───────────────────────────────────────────────────────
        await using Stream stream = fileStreamProvider.OpenRead(filePath);
        KeystoneExport export = await JsonSerializer.DeserializeAsync<KeystoneExport>(
            stream, JsonOptions, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"File '{filePath}' deserialized to null.");

        // Use the pipeline's pipeline ID as the partition key for all canonical entities.
        // export.ExportMetadata.CuId (e.g. "BETA-CU-001") is the source-system identifier
        // and is stored separately in CuRegistry.CuName / CoreBankingSystem metadata.
        string cuId         = CreditUnionId;
        string batchId      = Guid.NewGuid().ToString();
        string sourceFile   = Path.GetFileName(filePath);
        DateOnly today        = DateOnly.FromDateTime(DateTime.UtcNow);

        logger.LogInformation(
            "Pipeline [{CreditUnionId}] deserialized {Count} members from {File}",
            CreditUnionId, export.Members.Count, sourceFile);

        // ── Map each member ───────────────────────────────────────────────────
        List<CuMember> members           = [];
        List<CuAccount> accounts         = [];
        List<CuLoan> loans               = [];
        List<CuTransaction> transactions = [];
        List<CuJointOwner> jointOwners   = [];
        List<PipelineError> errors        = [];

        for (int i = 0; i < export.Members.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            KeystoneMember src = export.Members[i];

            try
            {
                // Member
                members.Add(KeystoneMemberMapper.Map(src, cuId, batchId, sourceFile));

                // Accounts + Transactions
                foreach (KeystoneShare share in src.Shares)
                {
                    string accountId = KeystoneAccountMapper.BuildAccountId(cuId, src.MemberKey, share.ShareId);
                    accounts.Add(KeystoneAccountMapper.Map(share, cuId, src.MemberKey, batchId, sourceFile));

                    for (int t = 0; t < share.Transactions.Count; t++)
                    {
                        transactions.Add(KeystoneTransactionMapper.Map(
                            share.Transactions[t], cuId, accountId, src.MemberKey, t, batchId, sourceFile));
                    }
                }

                // Loans
                foreach (KeystoneLoan loan in src.Loans)
                    loans.Add(KeystoneLoanMapper.Map(loan, cuId, src.MemberKey, batchId, sourceFile));

                // Joint owners — one record per (primary, joint, account)
                foreach (string jointMemberId in src.JointOwners)
                {
                    foreach (KeystoneShare share in src.Shares)
                    {
                        jointOwners.Add(new CuJointOwner
                        {
                            CuId             = cuId,
                            PrimaryMemberId  = src.MemberKey,
                            JointMemberId    = jointMemberId,
                            AccountId        = KeystoneAccountMapper.BuildAccountId(cuId, src.MemberKey, share.ShareId),
                            RelationshipType = JointRelationshipType.Other,
                            EffectiveDate    = today,
                            IngestionBatchId = batchId
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Pipeline [{CreditUnionId}] failed to map member at index {Index} (key={Key})",
                    CreditUnionId, i, src.MemberKey);

                errors.Add(new PipelineError
                {
                    RowIndex  = i,
                    FieldName = nameof(src.MemberKey),
                    Message   = ex.Message,
                    RawValue  = src.MemberKey,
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

        // ── Build CuRegistry entry (upserted before any FK-dependent inserts) ─
        CuRegistry registry = new CuRegistry
        {
            CuId               = cuId,
            CuName             = export.ExportMetadata.CuName,
            CoreBankingSystem  = export.ExportMetadata.System,
            SourceFileFormat   = SourceFileFormat.Json,
            SourceBlobPath     = $"{CreditUnionId}/",
            OnboardingStatus   = OnboardingStatus.Active,
            UpdatedAt          = DateTime.UtcNow
        };

        logger.LogInformation(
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
