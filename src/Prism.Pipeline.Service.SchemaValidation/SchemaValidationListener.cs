using System.Text.Json;
using Prism.Pipeline.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Models;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Listeners.Base;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Listeners;

public class SchemaValidationListener
    : KafkaStageListenerBase<TransformCompletedEvent, SchemaValidationPassedEvent>
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly IBlobStorageService blobService;
    private readonly IKafkaProducer<SchemaValidationFailedEvent> failedProducer;
    private readonly IKafkaMetricsRepository  metrics;
    private readonly IPipelineTelemetryService telemetry;
    private readonly string cuId;

    public SchemaValidationListener(
        IKafkaConsumer<TransformCompletedEvent> consumer,
        IKafkaProducer<SchemaValidationPassedEvent> producer,
        IKafkaProducer<TransformCompletedEvent> dlqProducer,
        ITopicNamingService topicNaming,
        IOptions<KafkaOptions> kafkaOptions,
        ILogger<SchemaValidationListener> logger,
        IBlobStorageService blobService,
        IKafkaProducer<SchemaValidationFailedEvent> failedProducer,
        IKafkaMetricsRepository metrics,
        IPipelineTelemetryService telemetry,
        string cuId)
        : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger)
    {
        this.blobService    = blobService;
        this.failedProducer = failedProducer;
        this.metrics        = metrics;
        this.telemetry      = telemetry;
        this.cuId           = cuId;
    }

    protected override string CuId        => cuId;
    protected override string StageName   => "SchemaValidation";
    protected override string InputTopic  => topicNaming.SchemaValidationTopic(CuId);
    protected override string OutputTopic => topicNaming.RulesValidationTopic(CuId);
    protected override string DlqTopic    => topicNaming.SchemaValidationDlq(CuId);

    protected override async Task<SchemaValidationPassedEvent?> ProcessAsync(
        TransformCompletedEvent message,
        CancellationToken ct)
    {
        logger.LogDebug(
            "[{Stage}] CU {CuId} batch {BatchId} CorrelationId={CorrelationId}: validating schema of {BlobName}",
            StageName, CuId, message.BatchId, message.CorrelationId, message.ResultFilePath);

        // ResultFilePath now carries a pipeline-temp blob name — download to local temp first.
        string localPath = await blobService.DownloadToTempFileAsync(message.ResultFilePath, ct).ConfigureAwait(false);
        string json;
        try   { json = await File.ReadAllTextAsync(localPath, ct).ConfigureAwait(false); }
        finally { TryDeleteFile(localPath); }

        CanonicalPipelineResult result = JsonSerializer.Deserialize<CanonicalPipelineResult>(json, JsonOpts)
            ?? throw new InvalidOperationException(
                $"Deserialized null CanonicalPipelineResult from {message.ResultFilePath}");

        List<string> violations = [];

        if (result.Members is null || result.Members.Count == 0)
        {
            violations.Add("No members found in result — possible empty or corrupt source file");
        }
        else
        {
            for (int i = 0; i < result.Members.Count; i++)
            {
                if (string.IsNullOrEmpty(result.Members[i].MemberId))
                    violations.Add($"Member at index {i} is missing MemberId");
            }
        }

        if (violations.Count > 0)
        {
            await failedProducer.ProduceAsync(
                DlqTopic,
                new SchemaValidationFailedEvent(
                    CuId:          CuId,
                    BatchId:       message.BatchId,
                    Violations:    violations.ToArray(),
                    CorrelationId: message.CorrelationId)).ConfigureAwait(false);

            logger.LogError(
                "[{Stage}] CU {CuId} batch {BatchId} failed schema validation: {Count} violation(s)",
                StageName, CuId, message.BatchId, violations.Count);

            return null;
        }

        logger.LogInformation(
            "[{Stage}] CU {CuId} batch {BatchId} passed schema validation ({Members} members)",
            StageName, CuId, message.BatchId, result.Members!.Count);

        await telemetry.TrackSchemaDetectedAsync(
            CuId, message.CorrelationId.ToString(),
            schemaFingerprint: $"members-{result.Members.Count}",
            columnCount: result.Members.Count)
            .ConfigureAwait(false);

        return new SchemaValidationPassedEvent(
            CuId:             CuId,
            BatchId:          message.BatchId,
            ResultFilePath:   message.ResultFilePath,
            CorrelationId:    message.CorrelationId,
            OriginalBlobName: message.OriginalBlobName);
    }

    protected override async Task OnStageCompletedAsync(
        TransformCompletedEvent input, SchemaValidationPassedEvent? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct)
    {
        await metrics.UpdateBatchJourneyAsync(new BatchJourneyUpdate(
            CorrelationId:     input.CorrelationId,
            SchemaValidatedAt: completedAt), ct).ConfigureAwait(false);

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
