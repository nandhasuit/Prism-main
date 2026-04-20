using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence;

/// <summary>
/// EF Core DbContext mapped to the existing Azure SQL canonical schema.
/// No migrations — tables are already created. Schema: cfl.* and audit.*
/// </summary>
public class CanonicalDbContext : DbContext
{
    public CanonicalDbContext(DbContextOptions<CanonicalDbContext> options)
        : base(options) { }

    public DbSet<CuMemberEntity>      CuMembers      => Set<CuMemberEntity>();
    public DbSet<CuAccountEntity>     CuAccounts     => Set<CuAccountEntity>();
    public DbSet<CuLoanEntity>        CuLoans        => Set<CuLoanEntity>();
    public DbSet<CuTransactionEntity> CuTransactions => Set<CuTransactionEntity>();
    public DbSet<CuJointOwnerEntity>  CuJointOwners  => Set<CuJointOwnerEntity>();
    public DbSet<IngestionBatchEntity> IngestionBatches => Set<IngestionBatchEntity>();
    public DbSet<CuRegistryEntity>               CuRegistry               => Set<CuRegistryEntity>();
    public DbSet<PipelineValidationReportEntity> PipelineValidationReports => Set<PipelineValidationReportEntity>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // ── cfl.CU_Members ────────────────────────────────────────────────────
        builder.Entity<CuMemberEntity>(e =>
        {
            e.ToTable("CU_Members", "cfl");
            e.HasKey(x => new { x.CuId, x.MemberId });
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.MemberId).HasMaxLength(50);
            e.Property(x => x.FirstName).HasMaxLength(100);
            e.Property(x => x.LastName).HasMaxLength(100);
            e.Property(x => x.State).HasMaxLength(2);
            e.Property(x => x.ZipCode).HasMaxLength(10);
            e.Property(x => x.MemberStatus).HasMaxLength(20);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.Income).HasPrecision(18, 4);
        });

        // ── cfl.CU_Accounts ───────────────────────────────────────────────────
        builder.Entity<CuAccountEntity>(e =>
        {
            e.ToTable("CU_Accounts", "cfl");
            e.HasKey(x => new { x.CuId, x.AccountId });
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.AccountId).HasMaxLength(100);
            e.Property(x => x.MemberId).HasMaxLength(50);
            e.Property(x => x.AccountType).HasMaxLength(30);
            e.Property(x => x.AccountStatus).HasMaxLength(20);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.Balance).HasPrecision(18, 4);
            e.Property(x => x.AvailableBalance).HasPrecision(18, 4);
            e.Property(x => x.InterestRate).HasPrecision(10, 6);
        });

        // ── cfl.CU_Loans ──────────────────────────────────────────────────────
        builder.Entity<CuLoanEntity>(e =>
        {
            e.ToTable("CU_Loans", "cfl");
            e.HasKey(x => new { x.CuId, x.LoanId });
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.LoanId).HasMaxLength(50);
            e.Property(x => x.MemberId).HasMaxLength(50);
            e.Property(x => x.LoanType).HasMaxLength(30);
            e.Property(x => x.LoanPurpose).HasMaxLength(30);
            e.Property(x => x.LoanChannel).HasMaxLength(20);
            e.Property(x => x.DelinquencyStatus).HasMaxLength(20);
            e.Property(x => x.CollateralType).HasMaxLength(20);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.LoanAmount).HasPrecision(18, 4);
            e.Property(x => x.CurrentBalance).HasPrecision(18, 4);
            e.Property(x => x.InterestRate).HasPrecision(10, 6);
            e.Property(x => x.MonthlyPaymentAmount).HasPrecision(18, 4);
            e.Property(x => x.CollateralValue).HasPrecision(18, 4);
            e.Property(x => x.DebtToIncomeRatio).HasPrecision(5, 4);
        });

        // ── cfl.CU_Transactions ───────────────────────────────────────────────
        builder.Entity<CuTransactionEntity>(e =>
        {
            e.ToTable("CU_Transactions", "cfl");
            e.HasKey(x => new { x.CuId, x.TransactionId });
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.TransactionId).HasMaxLength(50);
            e.Property(x => x.AccountId).HasMaxLength(100);
            e.Property(x => x.MemberId).HasMaxLength(50);
            e.Property(x => x.TransactionType).HasMaxLength(30);
            e.Property(x => x.Channel).HasMaxLength(20);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.Amount).HasPrecision(18, 4);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 4);
        });

        // ── cfl.CU_JointOwners ────────────────────────────────────────────────
        builder.Entity<CuJointOwnerEntity>(e =>
        {
            e.ToTable("CU_JointOwners", "cfl");
            e.HasKey(x => new { x.CuId, x.PrimaryMemberId, x.JointMemberId, x.AccountId });
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.PrimaryMemberId).HasMaxLength(50);
            e.Property(x => x.JointMemberId).HasMaxLength(50);
            e.Property(x => x.AccountId).HasMaxLength(100);
            e.Property(x => x.RelationshipType).HasMaxLength(20);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
        });

        // ── audit.IngestionBatches ────────────────────────────────────────────
        builder.Entity<IngestionBatchEntity>(e =>
        {
            e.ToTable("IngestionBatches", "audit");
            e.HasKey(x => x.IngestionBatchId);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.RunType).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.SourceFilePath).HasMaxLength(500);
            // DurationSeconds is a DB-computed column — not mapped to entity, EF ignores it automatically
        });

        // ── cfl.CU_Registry ───────────────────────────────────────────────────
        builder.Entity<CuRegistryEntity>(e =>
        {
            e.ToTable("CU_Registry", "cfl");
            e.HasKey(x => x.CuId);
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.CuName).HasColumnName("CU_Name").HasMaxLength(200);
            e.Property(x => x.CoreBankingSystem).HasMaxLength(100);
            e.Property(x => x.SourceFileFormat).HasMaxLength(20);
            e.Property(x => x.OnboardingStatus).HasMaxLength(20);
            e.Property(x => x.SourceBlobPath).HasMaxLength(500);
            e.Property(x => x.StateEnteredAt).HasColumnName("StateEnteredAt");
        });

        // ── audit.PipelineValidationReports ──────────────────────────────────
        builder.Entity<PipelineValidationReportEntity>(e =>
        {
            e.ToTable("PipelineValidationReports", "audit");
            e.HasKey(x => x.IngestionBatchId);
            e.Property(x => x.IngestionBatchId).HasMaxLength(50);
            e.Property(x => x.CuId).HasColumnName("CU_ID").HasMaxLength(50);
            e.Property(x => x.SourceFileName).HasMaxLength(500);
            e.Property(x => x.OverallStatus).HasMaxLength(20);
            e.Property(x => x.GateDetailsJson).HasColumnType("nvarchar(max)");
        });
    }
}
