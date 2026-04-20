using Microsoft.EntityFrameworkCore.Storage;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IPipelineResultRepository"/>.
/// Saves the entire run (log + member records + errors) in one transaction.
/// </summary>
public sealed class PipelineResultRepository : IPipelineResultRepository
{
    private readonly PipelineDbContext db;

    public PipelineResultRepository(PipelineDbContext db)
    {
        this.db = db;
    }

    public async Task SaveAsync(PipelineResult result, CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // 1. Write the run log first to get its Id
        PipelineRunLogEntity runLog = new PipelineRunLogEntity
        {
            CreditUnionId  = result.CreditUnionId,
            SourceFilePath = result.SourceFilePath,
            ProcessedAt    = result.ProcessedAt,
            TotalRows      = result.TotalRows,
            SuccessCount   = result.Records.Count,
            ErrorCount     = result.Errors.Count,
            IsSuccess      = result.IsSuccess
        };

        db.PipelineRunLogs.Add(runLog);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false); // flush to get runLog.Id

        // 2. Write member records
        if (result.Records.Count > 0)
        {
            IEnumerable<MemberRecordEntity> memberEntities = result.Records.Select(r => new MemberRecordEntity
            {
                RunLogId        = runLog.Id,
                MemberId        = r.MemberId,
                CreditUnionId   = r.CreditUnionId,
                FirstName       = r.FirstName,
                LastName        = r.LastName,
                DateOfBirth     = r.DateOfBirth,
                SsnLastFour     = r.SsnLastFour,
                Email           = r.Email,
                Phone           = r.Phone,
                AddressLine1    = r.Address?.Line1,
                AddressLine2    = r.Address?.Line2,
                AddressCity     = r.Address?.City,
                AddressState    = r.Address?.State,
                AddressZipCode  = r.Address?.ZipCode,
                AddressCountry  = r.Address?.Country,
                AccountNumber   = r.AccountNumber,
                LoanBalanceCents = r.LoanBalanceCents,
                EnrollmentDate  = r.EnrollmentDate,
                ProcessedAt     = r.ProcessedAt
            });

            await db.MemberRecords.AddRangeAsync(memberEntities, cancellationToken).ConfigureAwait(false);
        }

        // 3. Write row-level errors
        if (result.Errors.Count > 0)
        {
            IEnumerable<PipelineRunErrorEntity> errorEntities = result.Errors.Select(e => new PipelineRunErrorEntity
            {
                RunLogId  = runLog.Id,
                RowIndex  = e.RowIndex,
                FieldName = e.FieldName,
                Message   = e.Message,
                Severity  = e.Severity.ToString(),
                RawValue  = e.RawValue
            });

            await db.PipelineRunErrors.AddRangeAsync(errorEntities, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }
}
