using System.Text.Json;
using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners.Base;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners;

public class TransformListener
    : KafkaStageListenerBase<BlobDownloadCompletedEvent, TransformCompletedEvent>
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    private readonly ICanonicalPipeline pipeline;
    private readonly IBlobStorageService blobService;
    private readonly PipelineOptions pipelineOptions;
    private readonly IKafkaProducer<MemberTransformFailedEvent> memberFailedProducer;
    private readonly IKafkaProducer<BatchAbortedEvent>          batchAbortedProducer;
    private readonly IKafkaProducer<StageFailedEvent>           stageFailedProducer;
    private readonly IKafkaMetricsRepository                    metrics;
    private readonly IPipelineTelemetryService                   telemetry;
    private readonly string cuId;

    public TransformListener(
        IKafkaConsumer<BlobDownloadCompletedEvent> consumer,
        IKafkaProducer<TransformCompletedEvent> producer,
        IKafkaProducer<BlobDownloadCompletedEvent> dlqProducer,
        ITopicNamingService topicNaming,
        IOptions<KafkaOptions> kafkaOptions,
        ILogger<TransformListener> logger,
        IEnumerable<ICanonicalPipeline> pipelines,
        IBlobStorageService blobService,
        IOptions<PipelineOptions> pipelineOptions,
        IKafkaProducer<MemberTransformFailedEvent> memberFailedProducer,
        IKafkaProducer<BatchAbortedEvent> batchAbortedProducer,
        IKafkaProducer<StageFailedEvent> stageFailedProducer,
        IKafkaMetricsRepository metrics,
        IPipelineTelemetryService telemetry,
        string cuId)
        : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger)
    {
        ICanonicalPipeline[] matched = pipelines.Where(a => a.CreditUnionId == cuId).ToArray();
        if (matched.Length != 1)
            throw new InvalidOperationException(
                $"TransformListener for CU '{cuId}' expected exactly 1 ICanonicalPipeline with " +
                $"CreditUnionId == '{cuId}', but found {matched.Length}: " +
                $"[{string.Join(", ", pipelines.Select(a => $"{a.GetType().Name}={a.CreditUnionId}"))}]");
        this.pipeline = matched[0];

        logger.LogInformation(
            "[Transform] CU {CuId} → using pipeline {PipelineType}",
            cuId, this.pipeline.GetType().Name);

        this.blobService          = blobService;
        this.pipelineOptions      = pipelineOptions.Value;
        this.memberFailedProducer = memberFailedProducer;
        this.batchAbortedProducer = batchAbortedProducer;
        this.stageFailedProducer  = stageFailedProducer;
        this.metrics              = metrics;
        this.telemetry            = telemetry;
        this.cuId                 = cuId;
    }

    protected override string CuId        => cuId;
    protected override string StageName   => "Transform";
    protected override string InputTopic  => topicNaming.TransformTopic(CuId);
    protected override string OutputTopic => topicNaming.SchemaValidationTopic(CuId);
    protected override string DlqTopic    => topicNaming.TransformDlq(CuId);

    protected override async Task<TransformCompletedEvent?> ProcessAsync(
        BlobDownloadCompletedEvent message,
        CancellationToken ct)
    {
        Guid    batchId    = Guid.NewGuid();
        string? localSourcePath = null;
        string? resultPath = null;

        logger.LogDebug(
            "[{Stage}] CU {CuId} CorrelationId={CorrelationId}: transforming file {FilePath}",
            StageName, CuId, message.CorrelationId, message.TempFilePath);

        try
        {
            // TempFilePath now carries a pipeline-temp blob name — download to a local temp file first.
            localSourcePath = await blobService.DownloadToTempFileAsync(message.TempFilePath, ct).ConfigureAwait(false);

            CanonicalPipelineResult result = await pipeline.ProcessFileAsync(localSourcePath, ct).ConfigureAwait(false);

            foreach (PipelineError error in result.Errors)
            {
                string memberRef = error.RawValue ?? error.FieldName ?? $"row-{error.RowIndex}";

                await memberFailedProducer.ProduceAsync(
                    DlqTopic,
                    new MemberTransformFailedEvent(
                        CuId:          CuId,
                        BatchId:       batchId,
                        MemberNumber:  memberRef,
                        ErrorMessage:  error.Message,
                        CorrelationId: message.CorrelationId)).ConfigureAwait(false);
            }

            double errorPct = result.Members.Count == 0
                ? 0.0
                : result.Errors.Count * 100.0 / result.Members.Count;

            if (errorPct > pipelineOptions.BatchAbortThresholdPercent)
            {
                string reason = $"Error rate {errorPct:F1}% exceeded threshold {pipelineOptions.BatchAbortThresholdPercent:F1}%";

                await batchAbortedProducer.ProduceAsync(
                    DlqTopic,
                    new BatchAbortedEvent(
                        CuId:          CuId,
                        BatchId:       batchId,
                        Reason:        reason,
                        ErrorCount:    result.Errors.Count,
                        CorrelationId: message.CorrelationId)).ConfigureAwait(false);

                logger.LogError(
                    "[{Stage}] Batch aborted for CU {CuId}: {Reason}", StageName, CuId, reason);

    
                return null;
            }

            resultPath = Path.Combine(Path.GetTempPath(), $"{batchId}.result.json");
            await File.WriteAllTextAsync(resultPath, JsonSerializer.Serialize(result, JsonOpts), ct).ConfigureAwait(false);

            // Upload result to pipeline-temp so downstream pods can access it.
            string resultBlobName = $"pipeline-temp/{message.CorrelationId}/result.json";
            await blobService.UploadAsync(resultBlobName, resultPath, ct).ConfigureAwait(false);

            logger.LogInformation(
                "[{Stage}] CU {CuId}: {Members} members, {Errors} errors → pipeline-temp blob {Blob}",
                StageName, CuId, result.Members.Count, result.Errors.Count, resultBlobName);

            await telemetry.TrackMappingAppliedAsync(CuId, message.CorrelationId.ToString(), "current")
                .ConfigureAwait(false);


            return new TransformCompletedEvent(
                CuId:             CuId,
                BatchId:          batchId,
                MemberCount:      result.Members.Count,
                ErrorCount:       result.Errors.Count,
                ResultFilePath:   resultBlobName,
                CorrelationId:    message.CorrelationId,
                OriginalBlobName: message.OriginalBlobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "[{Stage}] CU {CuId} CorrelationId={CorrelationId}: unhandled exception transforming {FilePath} — will retry or route to DLQ",
                StageName, CuId, message.CorrelationId, message.TempFilePath);
            throw;
        }
        finally
        {
            TryDeleteFile(localSourcePath);
            TryDeleteFile(resultPath);
        }
    }

    protected override async Task OnDlqAsync(BlobDownloadCompletedEvent message, Exception lastException, CancellationToken ct)
    {
        await stageFailedProducer.ProduceAsync(
            DlqTopic,
            new StageFailedEvent(
                CuId:            CuId,
                StageName:       StageName,
                OriginalTopic:   InputTopic,
                Reason:          lastException.Message,
                OriginalPayload: JsonSerializer.Serialize(message),
                CorrelationId:   message.CorrelationId,
                Timestamp:       DateTimeOffset.UtcNow),
            ct).ConfigureAwait(false);
    }

    protected override async Task OnStageCompletedAsync(
        BlobDownloadCompletedEvent input, TransformCompletedEvent? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct)
    {
        await metrics.UpdateBatchJourneyAsync(new BatchJourneyUpdate(
            CorrelationId: input.CorrelationId,
            BatchId:       output?.BatchId,
            RecordsIn:     output?.MemberCount,
            TransformedAt: completedAt), ct).ConfigureAwait(false);

        await metrics.RecordStageTimingAsync(new PipelineStageTimingEntity
        {
            CorrelationId = input.CorrelationId,
            CuId          = CuId,
            StageName     = StageName,
            StartedAt     = startedAt,
            CompletedAt   = completedAt,
            DurationMs    = (long)(completedAt - startedAt).TotalMilliseconds,
        }, ct).ConfigureAwait(false);
    }
}
