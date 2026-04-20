using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Core.Models.Canonical;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ICanonicalRepository"/>.
/// Persists all canonical entities to the existing Azure SQL schema in one transaction.
///
/// Load strategies per entity type:
///   CuMember, CuAccount, CuLoan  → UPSERT: load all existing PKs in one query, then
///                                   AddRange (inserts) + UpdateRange (updates); EF Core 8
///                                   batches the resulting statements automatically.
///   CuTransaction                → INSERT-only: load all existing IDs in one query, skip dupes.
///   CuJointOwner                 → FULL REPLACE per CU (ExecuteDeleteAsync then AddRange).
///   IngestionBatch               → INSERT (single row).
/// </summary>
public sealed class CanonicalRepository : ICanonicalRepository
{
    private readonly CanonicalDbContext db;

    public CanonicalRepository(CanonicalDbContext db)
    {
        this.db = db;
    }

    public async Task SaveAsync(CanonicalPipelineResult result, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = db.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            // Clear tracked entities so retries don't hit "already tracked" conflicts.
            db.ChangeTracker.Clear();

            await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            string cuId = result.Registry.CuId;
            DateTime now  = DateTime.UtcNow;

            // 1. CU_Registry — single-row upsert; must exist before FK-dependent inserts
            await UpsertRegistryAsync(result.Registry, now, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // 2. IngestionBatch — single-row insert; must exist before Members (FK: IngestionBatchId)
            await UpsertBatchAsync(result.Batch, cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // 3. Members — bulk upsert; must be saved before Accounts, Loans, JointOwners
            await BulkUpsertMembersAsync(cuId, result.Members, now, cancellationToken).ConfigureAwait(false);

            // 4. Accounts — bulk upsert; must be saved before Transactions (FK: AccountId)
            await BulkUpsertAccountsAsync(cuId, result.Accounts, now, cancellationToken).ConfigureAwait(false);

            // 5. Loans — bulk upsert
            await BulkUpsertLoansAsync(cuId, result.Loans, now, cancellationToken).ConfigureAwait(false);

            // 6. Transactions — bulk insert-only (skip existing)
            await BulkInsertNewTransactionsAsync(cuId, result.Transactions, cancellationToken).ConfigureAwait(false);

            // 7. Joint owners — full replace per CU
            if (result.JointOwners.Count > 0)
            {
                await db.CuJointOwners
                    .Where(j => j.CuId == cuId)
                    .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

                db.CuJointOwners.AddRange(result.JointOwners.Select(ToJointOwnerEntity));
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    // ── Bulk upsert helpers ───────────────────────────────────────────────────

    private async Task BulkUpsertMembersAsync(
        string cuId, IReadOnlyList<CuMember> members, DateTime now, CancellationToken ct)
    {
        Dictionary<string, DateTime> existing = await db.CuMembers
            .Where(m => m.CuId == cuId)
            .Select(m => new { m.MemberId, m.CreatedAt })
            .ToDictionaryAsync(m => m.MemberId, m => m.CreatedAt, ct).ConfigureAwait(false);

        List<CuMemberEntity> inserts = new List<CuMemberEntity>(members.Count);
        List<CuMemberEntity> updates = new List<CuMemberEntity>(existing.Count);

        foreach (CuMember src in members)
        {
            CuMemberEntity entity = ToMemberEntity(src, now);
            if (existing.TryGetValue(src.MemberId, out DateTime createdAt))
            {
                entity.CreatedAt = createdAt;
                updates.Add(entity);
            }
            else
            {
                entity.CreatedAt = now;
                inserts.Add(entity);
            }
        }

        db.CuMembers.AddRange(inserts);
        db.CuMembers.UpdateRange(updates);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task BulkUpsertAccountsAsync(
        string cuId, IReadOnlyList<CuAccount> accounts, DateTime now, CancellationToken ct)
    {
        Dictionary<string, DateTime> existing = await db.CuAccounts
            .Where(a => a.CuId == cuId)
            .Select(a => new { a.AccountId, a.CreatedAt })
            .ToDictionaryAsync(a => a.AccountId, a => a.CreatedAt, ct).ConfigureAwait(false);

        List<CuAccountEntity> inserts = new List<CuAccountEntity>(accounts.Count);
        List<CuAccountEntity> updates = new List<CuAccountEntity>(existing.Count);

        foreach (CuAccount src in accounts)
        {
            CuAccountEntity entity = ToAccountEntity(src, now);
            if (existing.TryGetValue(src.AccountId, out DateTime createdAt))
            {
                entity.CreatedAt = createdAt;
                updates.Add(entity);
            }
            else
            {
                entity.CreatedAt = now;
                inserts.Add(entity);
            }
        }

        db.CuAccounts.AddRange(inserts);
        db.CuAccounts.UpdateRange(updates);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task BulkUpsertLoansAsync(
        string cuId, IReadOnlyList<CuLoan> loans, DateTime now, CancellationToken ct)
    {
        Dictionary<string, DateTime> existing = await db.CuLoans
            .Where(l => l.CuId == cuId)
            .Select(l => new { l.LoanId, l.CreatedAt })
            .ToDictionaryAsync(l => l.LoanId, l => l.CreatedAt, ct).ConfigureAwait(false);

        List<CuLoanEntity> inserts = new List<CuLoanEntity>(loans.Count);
        List<CuLoanEntity> updates = new List<CuLoanEntity>(existing.Count);

        foreach (CuLoan src in loans)
        {
            CuLoanEntity entity = ToLoanEntity(src, now);
            if (existing.TryGetValue(src.LoanId, out DateTime createdAt))
            {
                entity.CreatedAt = createdAt;
                updates.Add(entity);
            }
            else
            {
                entity.CreatedAt = now;
                inserts.Add(entity);
            }
        }

        db.CuLoans.AddRange(inserts);
        db.CuLoans.UpdateRange(updates);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task BulkInsertNewTransactionsAsync(
        string cuId, IReadOnlyList<CuTransaction> transactions, CancellationToken ct)
    {
        HashSet<string> existingIds = (await db.CuTransactions
            .Where(t => t.CuId == cuId)
            .Select(t => t.TransactionId)
            .ToListAsync(ct).ConfigureAwait(false))
            .ToHashSet();

        List<CuTransactionEntity> inserts = transactions
            .Where(t => !existingIds.Contains(t.TransactionId))
            .Select(ToTransactionEntity)
            .ToList();

        if (inserts.Count == 0) return;

        db.CuTransactions.AddRange(inserts);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    // ── Single-row upsert helpers ─────────────────────────────────────────────

    private async Task UpsertRegistryAsync(CuRegistry src, DateTime now, CancellationToken ct)
    {
        CuRegistryEntity entity = new CuRegistryEntity
        {
            CuId                 = src.CuId,
            CuName               = src.CuName,
            CoreBankingSystem    = src.CoreBankingSystem,
            SourceFileFormat     = src.SourceFileFormat,
            CohortId             = src.CohortId,
            SourceBlobPath       = src.SourceBlobPath,
            OnboardingStatus     = src.OnboardingStatus,
            ActiveMappingVersion = src.ActiveMappingVersion,
            Notes                = src.Notes,
            UpdatedAt            = now
        };

        CuRegistryEntity? existing = await db.CuRegistry.FindAsync(new object[] { src.CuId }, ct).ConfigureAwait(false);
        if (existing is null)
        {
            entity.CreatedAt      = now;
            entity.StateEnteredAt = now;
            db.CuRegistry.Add(entity);
        }
        else
        {
            entity.CreatedAt      = existing.CreatedAt;
            // Reset StateEnteredAt only when OnboardingStatus changes
            entity.StateEnteredAt = entity.OnboardingStatus != existing.OnboardingStatus
                ? now
                : existing.StateEnteredAt;
            db.Entry(existing).CurrentValues.SetValues(entity);
        }
    }

    private async Task UpsertBatchAsync(IngestionBatch src, CancellationToken ct)
    {
        IngestionBatchEntity entity = new IngestionBatchEntity
        {
            IngestionBatchId = src.IngestionBatchId,
            CuId             = src.CuId,
            RunType          = src.RunType,
            MappingVersion   = src.MappingVersion,
            SourceFilePath   = src.SourceFilePath,
            PipelineRunId    = src.PipelineRunId,
            Status           = src.Status,
            RowsRead         = src.RowsRead,
            RowsLoaded       = src.RowsLoaded,
            RowsFailed       = src.RowsFailed,
            ErrorMessage     = src.ErrorMessage,
            StartedAt        = src.StartedAt,
            CompletedAt      = src.CompletedAt
        };

        IngestionBatchEntity? existing = await db.IngestionBatches.FindAsync(new object[] { src.IngestionBatchId }, ct).ConfigureAwait(false);
        if (existing is null)
            db.IngestionBatches.Add(entity);
        else
            db.Entry(existing).CurrentValues.SetValues(entity);
    }

    // ── Entity mapping ────────────────────────────────────────────────────────

    private static CuMemberEntity ToMemberEntity(CuMember src, DateTime now) => new()
    {
        CuId               = src.CuId,
        MemberId           = src.MemberId,
        FirstName          = src.FirstName,
        LastName           = src.LastName,
        DateOfBirth        = src.DateOfBirth,
        Address            = src.Address,
        City               = src.City,
        State              = src.State,
        ZipCode            = src.ZipCode,
        PhoneNumber        = src.PhoneNumber,
        Email              = src.Email,
        MembershipOpenDate = src.MembershipOpenDate,
        MemberStatus       = src.MemberStatus,
        CreditScore        = src.CreditScore,
        Income             = src.Income,
        Employer           = src.Employer,
        IngestionBatchId   = src.IngestionBatchId,
        EffectiveDate      = src.EffectiveDate,
        UpdatedAt          = now,
        SourceSystemId     = src.SourceSystemId,
        SourceFileName     = src.SourceFileName
    };

    private static CuAccountEntity ToAccountEntity(CuAccount src, DateTime now) => new()
    {
        CuId             = src.CuId,
        AccountId        = src.AccountId,
        MemberId         = src.MemberId,
        AccountType      = src.AccountType,
        OpenDate         = src.OpenDate,
        AccountStatus    = src.AccountStatus,
        Balance          = src.Balance,
        AvailableBalance = src.AvailableBalance,
        InterestRate     = src.InterestRate,
        MaturityDate     = src.MaturityDate,
        IsSyntheticKey   = src.IsSyntheticKey,
        IngestionBatchId = src.IngestionBatchId,
        EffectiveDate    = src.EffectiveDate,
        UpdatedAt        = now,
        SourceFileName   = src.SourceFileName
    };

    private static CuLoanEntity ToLoanEntity(CuLoan src, DateTime now) => new()
    {
        CuId                     = src.CuId,
        LoanId                   = src.LoanId,
        MemberId                 = src.MemberId,
        LoanType                 = src.LoanType,
        LoanPurpose              = src.LoanPurpose,
        OriginationDate          = src.OriginationDate,
        LoanAmount               = src.LoanAmount,
        TermMonths               = src.TermMonths,
        LoanChannel              = src.LoanChannel,
        CurrentBalance           = src.CurrentBalance,
        InterestRate             = src.InterestRate,
        PaymentDueDate           = src.PaymentDueDate,
        MonthlyPaymentAmount     = src.MonthlyPaymentAmount,
        DelinquencyStatus        = src.DelinquencyStatus,
        DaysPastDue              = src.DaysPastDue,
        ChargeOffDate            = src.ChargeOffDate,
        CollateralType           = src.CollateralType,
        CollateralValue          = src.CollateralValue,
        CreditScoreAtOrigination = src.CreditScoreAtOrigination,
        DebtToIncomeRatio        = src.DebtToIncomeRatio,
        IngestionBatchId         = src.IngestionBatchId,
        EffectiveDate            = src.EffectiveDate,
        UpdatedAt                = now,
        SourceFileName           = src.SourceFileName
    };

    private static CuTransactionEntity ToTransactionEntity(CuTransaction src) => new()
    {
        CuId             = src.CuId,
        TransactionId    = src.TransactionId,
        AccountId        = src.AccountId,
        MemberId         = src.MemberId,
        TransactionDate  = src.TransactionDate,
        Amount           = src.Amount,
        TransactionType  = src.TransactionType,
        Description      = src.Description,
        Channel          = src.Channel,
        BalanceAfter     = src.BalanceAfter,
        IsSyntheticKey   = src.IsSyntheticKey,
        IngestionBatchId = src.IngestionBatchId,
        SourceFileName   = src.SourceFileName
    };

    private static CuJointOwnerEntity ToJointOwnerEntity(CuJointOwner src) => new()
    {
        CuId             = src.CuId,
        PrimaryMemberId  = src.PrimaryMemberId,
        JointMemberId    = src.JointMemberId,
        AccountId        = src.AccountId,
        RelationshipType = src.RelationshipType,
        EffectiveDate    = src.EffectiveDate,
        IngestionBatchId = src.IngestionBatchId
    };
}
