using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Validation.Models;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IPipelineValidationRepository"/>.
/// </summary>
public sealed class PipelineValidationRepository : IPipelineValidationRepository
{
    private readonly CanonicalDbContext db;

    public PipelineValidationRepository(CanonicalDbContext db)
    {
        this.db = db;
    }

    /// <inheritdoc />
    public async Task<DataSnapshot> QueryProdSnapshotAsync(
        string cuId,
        string ingestionBatchId,
        CancellationToken cancellationToken = default)
    {
        int memberCount = await db.CuMembers
            .CountAsync(m => m.CuId == cuId && m.IngestionBatchId == ingestionBatchId, cancellationToken).ConfigureAwait(false);

        int accountCount = await db.CuAccounts
            .CountAsync(a => a.CuId == cuId && a.IngestionBatchId == ingestionBatchId, cancellationToken).ConfigureAwait(false);

        int loanCount = await db.CuLoans
            .CountAsync(l => l.CuId == cuId && l.IngestionBatchId == ingestionBatchId, cancellationToken).ConfigureAwait(false);

        int transactionCount = await db.CuTransactions
            .CountAsync(t => t.CuId == cuId && t.IngestionBatchId == ingestionBatchId, cancellationToken).ConfigureAwait(false);

        int jointOwnerCount = await db.CuJointOwners
            .CountAsync(j => j.CuId == cuId && j.IngestionBatchId == ingestionBatchId, cancellationToken).ConfigureAwait(false);

        return new DataSnapshot
        {
            Stage            = DataSnapshot.Stages.Prod,
            MemberCount      = memberCount,
            AccountCount     = accountCount,
            LoanCount        = loanCount,
            TransactionCount = transactionCount,
            JointOwnerCount  = jointOwnerCount,
        };
    }

    /// <inheritdoc />
    public async Task SaveReportAsync(
        PipelineValidationReport report,
        CancellationToken cancellationToken = default)
    {
        string gateDetails = JsonSerializer.Serialize(new
        {
            report.SourceSnapshot,
            report.TransformedSnapshot,
            report.ReadyForProdSnapshot,
            report.ProdSnapshot,
            Gate1 = new
            {
                report.Gate1_SourceToTransformed.GateId,
                report.Gate1_SourceToTransformed.Description,
                report.Gate1_SourceToTransformed.Passed,
                report.Gate1_SourceToTransformed.CountGaps,
                report.Gate1_SourceToTransformed.ConsistencyFailures,
            },
            Gate2 = new
            {
                report.Gate2_SourceToReadyForProd.GateId,
                report.Gate2_SourceToReadyForProd.Description,
                report.Gate2_SourceToReadyForProd.Passed,
                report.Gate2_SourceToReadyForProd.CountGaps,
                report.Gate2_SourceToReadyForProd.ConsistencyFailures,
            },
            Gate3 = new
            {
                report.Gate3_SourceToProd.GateId,
                report.Gate3_SourceToProd.Description,
                report.Gate3_SourceToProd.Passed,
                report.Gate3_SourceToProd.CountGaps,
                report.Gate3_SourceToProd.ConsistencyFailures,
            },
        });

        PipelineValidationReportEntity entity = new PipelineValidationReportEntity
        {
            IngestionBatchId     = report.IngestionBatchId,
            CuId                 = report.CuId,
            SourceFileName       = report.SourceFileName,
            ReportedAt           = report.ReportedAt,
            OverallStatus        = report.OverallStatus.ToString(),
            AllGatesPassed       = report.AllGatesPassed,
            TotalErrors          = report.TotalErrors,
            TotalWarnings        = report.TotalWarnings,
            Gate1Passed          = report.Gate1_SourceToTransformed.Passed,
            Gate1ErrorCount      = report.Gate1_SourceToTransformed.ErrorCount,
            Gate2Passed          = report.Gate2_SourceToReadyForProd.Passed,
            Gate2ErrorCount      = report.Gate2_SourceToReadyForProd.ErrorCount,
            Gate3Passed          = report.Gate3_SourceToProd.Passed,
            Gate3ErrorCount      = report.Gate3_SourceToProd.ErrorCount,
            SourceMemberCount    = report.SourceSnapshot.MemberCount,
            SourceAccountCount   = report.SourceSnapshot.AccountCount,
            SourceLoanCount      = report.SourceSnapshot.LoanCount,
            SourceTransactionCount = report.SourceSnapshot.TransactionCount,
            ProdMemberCount      = report.ProdSnapshot.MemberCount,
            ProdAccountCount     = report.ProdSnapshot.AccountCount,
            ProdLoanCount        = report.ProdSnapshot.LoanCount,
            ProdTransactionCount = report.ProdSnapshot.TransactionCount,
            DqBlocked            = report.ReadyForProdSnapshot.DqBlocked,
            DqWarnings           = report.ReadyForProdSnapshot.DqWarnings,
            GateDetailsJson      = gateDetails,
        };

        PipelineValidationReportEntity? existing = await db.PipelineValidationReports
            .FindAsync(new object[] { report.IngestionBatchId }, cancellationToken).ConfigureAwait(false);

        if (existing is null)
            db.PipelineValidationReports.Add(entity);
        else
            db.Entry(existing).CurrentValues.SetValues(entity);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
