using System.Text.Json;
using Prism.Pipeline.Observability;
using Prism.Pipeline.Observability.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners.Base;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners;

public class IngestionListener
    : KafkaStageListenerBase<BlobDiscoveredEvent, BlobDownloadCompletedEvent>
{
    private readonly IBlobStorageService                 blobService;
    private readonly IKafkaProducer<StageFailedEvent>   stageFailedProducer;
    private readonly IKafkaMetricsRepository             metrics;
    private readonly IPipelineTelemetryService            telemetry;
    private readonly string cuId;

    public IngestionListener(
        IKafkaConsumer<BlobDiscoveredEvent> consumer,
        IKafkaProducer<BlobDownloadCompletedEvent> producer,
        IKafkaProducer<BlobDiscoveredEvent> dlqProducer,
        ITopicNamingService topicNaming,
        IOptions<KafkaOptions> kafkaOptions,
        ILogger<IngestionListener> logger,
        IBlobStorageService blobService,
        IKafkaProducer<StageFailedEvent> stageFailedProducer,
        IKafkaMetricsRepository metrics,
        IPipelineTelemetryService telemetry,
        string cuId)
        : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger)
    {
        this.blobService          = blobService;
        this.stageFailedProducer  = stageFailedProducer;
        this.metrics              = metrics;
        this.telemetry            = telemetry;
        this.cuId                 = cuId;
    }

    protected override string CuId        => cuId;
    protected override string StageName   => "Ingestion";
    protected override string InputTopic  => topicNaming.IngestionTopic(CuId);
    protected override string OutputTopic => topicNaming.TransformTopic(CuId);
    protected override string DlqTopic    => topicNaming.IngestionDlq(CuId);

    protected override async Task<BlobDownloadCompletedEvent?> ProcessAsync(
        BlobDiscoveredEvent message,
        CancellationToken ct)
    {
        string correlationId = message.CorrelationId.ToString();

        var blobCtx = new BlobEventContext
        {
            BlobName             = message.FileName,
            BlobPath             = message.BlobUri,
            EventTime            = message.DiscoveredAt,
            TriggerReceivedTime  = DateTimeOffset.UtcNow,
            TriggerLatencyMs     = (long)(DateTimeOffset.UtcNow - message.DiscoveredAt).TotalMilliseconds,
            ContainerName        = string.Empty,
        };
        await telemetry.TrackBlobReceivedAsync(CuId, correlationId, blobCtx).ConfigureAwait(false);
        await telemetry.TrackIngestionStartedAsync(CuId, correlationId).ConfigureAwait(false);

        string? tempPath = null;

        logger.LogDebug(
            "[{Stage}] CU {CuId} CorrelationId={CorrelationId}: downloading blob {Blob}",
            StageName, CuId, message.CorrelationId, message.BlobUri);

        try
        {
            tempPath = await blobService.DownloadToTempFileAsync(message.BlobUri, ct).ConfigureAwait(false);

            logger.LogInformation(
                "[{Stage}] Downloaded {Blob} → {TempPath}", StageName, message.BlobUri, tempPath);

            // Upload to pipeline-temp so downstream pods can access it cross-pod.
            string extension    = Path.GetExtension(tempPath);
            string pipelineTempBlob = $"pipeline-temp/{message.CorrelationId}/source{extension}";
            await blobService.UploadAsync(pipelineTempBlob, tempPath, ct).ConfigureAwait(false);

            logger.LogInformation(
                "[{Stage}] Staged {Blob} → pipeline-temp blob {PipelineBlob}", StageName, message.BlobUri, pipelineTempBlob);

            return new BlobDownloadCompletedEvent(
                CuId:              CuId,
                TempFilePath:      pipelineTempBlob,
                FileExtension:     extension,
                CorrelationId:     message.CorrelationId,
                OriginalBlobName:  message.BlobUri);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "[{Stage}] CU {CuId} CorrelationId={CorrelationId}: unhandled exception downloading {Blob} — will retry or route to DLQ",
                StageName, CuId, message.CorrelationId, message.BlobUri);
            throw;
        }
        finally
        {
            TryDeleteFile(tempPath);
        }
    }

    protected override async Task OnDlqAsync(BlobDiscoveredEvent message, Exception lastException, CancellationToken ct)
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
        BlobDiscoveredEvent input, BlobDownloadCompletedEvent? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct)
    {
        await metrics.UpdateBatchJourneyAsync(new BatchJourneyUpdate(
            CorrelationId: input.CorrelationId,
            CuId:          input.CuId,
            BlobName:      input.BlobUri,
            IngestedAt:    startedAt,
            FinalStatus:   "InProgress"), ct).ConfigureAwait(false);

        await metrics.RecordStageTimingAsync(new PipelineStageTimingEntity
        {
            CorrelationId = input.CorrelationId,
            CuId          = input.CuId,
            StageName     = StageName,
            StartedAt     = startedAt,
            CompletedAt   = completedAt,
            DurationMs    = (long)(completedAt - startedAt).TotalMilliseconds,
        }, ct).ConfigureAwait(false);
    }
}
