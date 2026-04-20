using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Singleton implementation of <see cref="IKafkaMetricsRepository"/>.
/// Uses <see cref="IDbContextFactory{PipelineDbContext}"/> so each operation
/// opens its own short-lived DbContext — safe to call from singleton BackgroundServices.
/// </summary>
public sealed class KafkaMetricsRepository : IKafkaMetricsRepository
{
    private readonly IDbContextFactory<PipelineDbContext> factory;

    public KafkaMetricsRepository(IDbContextFactory<PipelineDbContext> factory)
        => this.factory = factory;

    /// <inheritdoc />
    public async Task SaveTopicOffsetsAsync(
        IReadOnlyList<KafkaTopicOffsetEntity> offsets,
        CancellationToken ct = default)
    {
        if (offsets.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.KafkaTopicOffsets.AddRange(offsets);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SaveConsumerGroupLagsAsync(
        IReadOnlyList<KafkaConsumerGroupLagEntity> lags,
        CancellationToken ct = default)
    {
        if (lags.Count == 0) return;
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.KafkaConsumerLags.AddRange(lags);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RecordStageTimingAsync(
        PipelineStageTimingEntity timing,
        CancellationToken ct = default)
    {
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        db.PipelineStageTimings.Add(timing);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SaveDlqEventAsync(
        DlqEventEntity dlqEvent,
        CancellationToken ct = default)
    {
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);

        // Deduplicate: if a row for this (CorrelationId, StageName) already exists,
        // increment RecurrenceCount instead of inserting a duplicate. This prevents
        // DlqMonitorService from flooding the table when Kafka offsets are reset and
        // history is replayed from the beginning.
        // Guid.Empty means the payload could not be parsed — skip dedup for those.
        if (dlqEvent.CorrelationId != Guid.Empty)
        {
            DlqEventEntity? existing = await db.DlqEvents
                .FirstOrDefaultAsync(
                    x => x.CorrelationId == dlqEvent.CorrelationId
                      && x.StageName     == dlqEvent.StageName,
                    ct)
                .ConfigureAwait(false);

            if (existing is not null)
            {
                existing.RecurrenceCount++;
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return;
            }
        }

        db.DlqEvents.Add(dlqEvent);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task UpdateBatchJourneyAsync(
        BatchJourneyUpdate update,
        CancellationToken ct = default)
    {
        await using PipelineDbContext db = await factory.CreateDbContextAsync(ct).ConfigureAwait(false);

        BatchJourneyEntity? existing = await db.BatchJourneys
            .FirstOrDefaultAsync(x => x.CorrelationId == update.CorrelationId, ct).ConfigureAwait(false);

        if (existing is null)
        {
            // First touch (Ingestion stage) — create the row.
            // Guard against a race condition: multiple pipeline stages run concurrently and may
            // both see null here before either commits. Catch the unique constraint violation and
            // fall through to the update path using the row the winner already inserted.
            existing = new BatchJourneyEntity
            {
                CorrelationId = update.CorrelationId,
                CuId          = update.CuId      ?? "",
                BlobName      = update.BlobName  ?? "",
                IngestedAt    = update.IngestedAt ?? DateTimeOffset.UtcNow,
                FinalStatus   = update.FinalStatus ?? "InProgress",
            };
            db.BatchJourneys.Add(existing);
            try
            {
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateException ex) when (
                ex.InnerException?.Message.Contains("UQ_BatchJourneys_CorrelationId") == true ||
                ex.InnerException?.Message.Contains("duplicate key") == true)
            {
                // Another concurrent stage won the INSERT race — reload and fall through to update.
                db.ChangeTracker.Clear();
                existing = await db.BatchJourneys
                    .FirstOrDefaultAsync(x => x.CorrelationId == update.CorrelationId, ct).ConfigureAwait(false);
                if (existing is null) throw;
            }
        }

        {
            // Subsequent stages — apply only the non-null fields
            if (update.CuId             is not null) existing.CuId             = update.CuId;
            if (update.BlobName         is not null) existing.BlobName         = update.BlobName;
            if (update.BatchId          is not null) existing.BatchId          = update.BatchId;
            if (update.RecordsIn        is not null) existing.RecordsIn        = update.RecordsIn;
            if (update.RecordsDropped   is not null) existing.RecordsDropped   = update.RecordsDropped;
            if (update.RecordsOut       is not null) existing.RecordsOut       = update.RecordsOut;
            if (update.TransformedAt    is not null) existing.TransformedAt    = update.TransformedAt;
            if (update.SchemaValidatedAt is not null) existing.SchemaValidatedAt = update.SchemaValidatedAt;
            if (update.RulesValidatedAt is not null) existing.RulesValidatedAt = update.RulesValidatedAt;
            if (update.FinalStatus      is not null) existing.FinalStatus      = update.FinalStatus;

            if (update.PublishedAt is not null)
            {
                existing.PublishedAt    = update.PublishedAt;
                existing.TotalDurationMs = (long)(update.PublishedAt.Value - existing.IngestedAt).TotalMilliseconds;
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
