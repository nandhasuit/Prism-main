using System.Text.Json;
using Prism.Pipeline.Observability;
using Prism.Pipeline.Observability.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Validation.Models;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners.Base;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Validation;

namespace Prism.Pipeline.Listeners;

public class PublishingListener
    : KafkaStageListenerBase<BusinessRuleValidationPassedEvent, PublishCompletedEvent>
{
    private static readonly string NoopTopic = "pipeline_noop";
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly ICanonicalRepository              repository;
    private readonly IBlobStorageService               blobService;
    private readonly IPipelineValidationService        validationService;
    private readonly IPipelineValidationRepository     validationRepo;
    private readonly IKafkaProducer<StageFailedEvent>  stageFailedProducer;
    private readonly IKafkaMetricsRepository           metrics;
    private readonly IPipelineTelemetryService          telemetry;
    private readonly string cuId;

    private int lastRecordsOut;

    public PublishingListener(
        IKafkaConsumer<BusinessRuleValidationPassedEvent> consumer,
        IKafkaProducer<PublishCompletedEvent>             producer,
        IKafkaProducer<BusinessRuleValidationPassedEvent> dlqProducer,
        ITopicNamingService                               topicNaming,
        IOptions<KafkaOptions>                            kafkaOptions,
        ILogger<PublishingListener>                       logger,
        ICanonicalRepository                              repository,
        IBlobStorageService                               blobService,
        IPipelineValidationService                        validationService,
        IPipelineValidationRepository                     validationRepo,
        IKafkaProducer<StageFailedEvent>                  stageFailedProducer,
        IKafkaMetricsRepository                           metrics,
        IPipelineTelemetryService                          telemetry,
        string                                            cuId)
        : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger)
    {
        this.repository           = repository;
        this.blobService          = blobService;
        this.validationService    = validationService;
        this.validationRepo       = validationRepo;
        this.stageFailedProducer  = stageFailedProducer;
        this.metrics              = metrics;
        this.telemetry            = telemetry;
        this.cuId                 = cuId;
    }

    protected override string CuId        => cuId;
    protected override string StageName   => "Publishing";
    protected override string InputTopic  => topicNaming.PublishingTopic(CuId);
    protected override string OutputTopic => NoopTopic;
    protected override string DlqTopic    => topicNaming.PublishingDlq(CuId);

    protected override async Task<PublishCompletedEvent?> ProcessAsync(
        BusinessRuleValidationPassedEvent message,
        CancellationToken ct)
    {
        string? localResultPath     = null;
        string? localValidationPath = null;
        try
        {
            // ResultFilePath and ValidationFilePath now carry pipeline-temp blob names.
            localResultPath = await blobService.DownloadToTempFileAsync(message.ResultFilePath, ct).ConfigureAwait(false);
            string json   = await File.ReadAllTextAsync(localResultPath, ct).ConfigureAwait(false);
            CanonicalPipelineResult result = JsonSerializer.Deserialize<CanonicalPipelineResult>(json, JsonOpts)
                ?? throw new InvalidOperationException(
                    $"Deserialized null CanonicalPipelineResult from {message.ResultFilePath}");

            await repository.SaveAsync(result, ct).ConfigureAwait(false);
            lastRecordsOut = result.Members.Count;

            logger.LogInformation(
                "[{Stage}] CU {CuId} batch {BatchId}: persisted {Members} members",
                StageName, CuId, message.BatchId, result.Members.Count);

            try
            {
                localValidationPath = await blobService.DownloadToTempFileAsync(message.ValidationFilePath, ct).ConfigureAwait(false);
                string validationJson = await File.ReadAllTextAsync(localValidationPath, ct).ConfigureAwait(false);
                ValidationSidecar? sidecar = JsonSerializer.Deserialize<ValidationSidecar>(validationJson, JsonOpts);

                if (sidecar is not null)
                {
                    DataSnapshot prodSnapshot = await validationRepo.QueryProdSnapshotAsync(
                        CuId, sidecar.IngestionBatchId, ct).ConfigureAwait(false);

                    PipelineValidationReport report = validationService.RunGate3AndBuildReport(
                        sourceSnapshot:       sidecar.SourceSnapshot,
                        transformedSnapshot:  sidecar.TransformedSnapshot,
                        readyForProdSnapshot: sidecar.ReadyForProdSnapshot,
                        prodSnapshot:         prodSnapshot,
                        gate1:                sidecar.Gate1,
                        gate2:                sidecar.Gate2,
                        ingestionBatchId:     sidecar.IngestionBatchId,
                        cuId:                 CuId,
                        sourceFileName:       sidecar.SourceFileName ?? string.Empty);

                    await validationRepo.SaveReportAsync(report, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "[{Stage}] CU {CuId} batch {BatchId}: Gate 3 validation failed — data saved, report missing",
                    StageName, CuId, message.BatchId);
            }

            string blobName = !string.IsNullOrEmpty(message.OriginalBlobName)
                ? message.OriginalBlobName
                : $"{result.CreditUnionId}/{result.Batch.SourceFilePath}";
            try
            {
                await blobService.ArchiveBlobAsync(blobName, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "[{Stage}] CU {CuId} batch {BatchId}: archive failed — data saved, manual archive needed for {BlobName}",
                    StageName, CuId, message.BatchId, blobName);
            }

            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "[{Stage}] CU {CuId} batch {BatchId} CorrelationId={CorrelationId}: unhandled exception during publishing",
                StageName, CuId, message.BatchId, message.CorrelationId);
            throw;
        }
        finally
        {
            TryDeleteFile(localResultPath);
            TryDeleteFile(localValidationPath);
            // Best-effort cleanup of pipeline-temp blobs (non-blocking).
            string sourceExt = Path.GetExtension(message.OriginalBlobName);
            _ = Task.WhenAll(
                blobService.DeleteBlobAsync(message.ResultFilePath),
                blobService.DeleteBlobAsync(message.ValidationFilePath),
                blobService.DeleteBlobAsync($"pipeline-temp/{message.CorrelationId}/source{sourceExt}"))
                .ContinueWith(_ => { });
        }
    }

    protected override async Task OnStageCompletedAsync(
        BusinessRuleValidationPassedEvent input, PublishCompletedEvent? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct)
    {
        await metrics.UpdateBatchJourneyAsync(new BatchJourneyUpdate(
            CorrelationId: input.CorrelationId,
            RecordsOut:    lastRecordsOut > 0 ? lastRecordsOut : null,
            PublishedAt:   completedAt,
            FinalStatus:   "Completed"), ct).ConfigureAwait(false);

        await metrics.RecordStageTimingAsync(new PipelineStageTimingEntity
        {
            CorrelationId = input.CorrelationId,
            CuId          = CuId,
            StageName     = StageName,
            StartedAt     = startedAt,
            CompletedAt   = completedAt,
            DurationMs    = (long)(completedAt - startedAt).TotalMilliseconds,
        }, ct).ConfigureAwait(false);

        long durationMs      = (long)(completedAt - startedAt).TotalMilliseconds;
        string correlationId = input.CorrelationId.ToString();

        var pm = new PipelineMetrics
        {
            IngestionStartTime        = startedAt,
            IngestionEndTime          = completedAt,
            TotalProcessingDurationMs = durationMs,
            RowsProcessed             = lastRecordsOut,
            RowsWrittenToTarget       = lastRecordsOut,
        };
        await telemetry.TrackIngestionCompletedAsync(CuId, correlationId, pm).ConfigureAwait(false);
        await telemetry.TrackRunCompletedAsync(CuId, correlationId,
            new RunMetrics { RowsProcessed = lastRecordsOut, DurationMs = durationMs }).ConfigureAwait(false);
    }

    protected override async Task OnDlqAsync(BusinessRuleValidationPassedEvent message, Exception lastException, CancellationToken ct)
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

    private sealed class ValidationSidecar
    {
        public DataSnapshot    SourceSnapshot       { get; set; } = new();
        public DataSnapshot    TransformedSnapshot  { get; set; } = new();
        public DataSnapshot    ReadyForProdSnapshot { get; set; } = new();
        public ValidationGate  Gate1                { get; set; } = new();
        public ValidationGate  Gate2                { get; set; } = new();
        public string          IngestionBatchId     { get; set; } = string.Empty;
        public string?         SourceFileName       { get; set; }
    }
}
