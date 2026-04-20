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

public class RulesValidationListener
    : KafkaStageListenerBase<SchemaValidationPassedEvent, BusinessRuleValidationPassedEvent>
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly IBlobStorageService              blobService;
    private readonly IPipelineValidationService       validationService;
    private readonly IKafkaProducer<StageFailedEvent> stageFailedProducer;
    private readonly IKafkaMetricsRepository          metrics;
    private readonly IPipelineTelemetryService         telemetry;
    private readonly string cuId;

    private int lastDqBlocked;

    public RulesValidationListener(
        IKafkaConsumer<SchemaValidationPassedEvent>           consumer,
        IKafkaProducer<BusinessRuleValidationPassedEvent>     producer,
        IKafkaProducer<SchemaValidationPassedEvent>           dlqProducer,
        ITopicNamingService                                   topicNaming,
        IOptions<KafkaOptions>                                kafkaOptions,
        ILogger<RulesValidationListener>                      logger,
        IBlobStorageService                                   blobService,
        IPipelineValidationService                            validationService,
        IKafkaProducer<StageFailedEvent>                      stageFailedProducer,
        IKafkaMetricsRepository                               metrics,
        IPipelineTelemetryService                              telemetry,
        string                                                cuId)
        : base(consumer, producer, dlqProducer, topicNaming, kafkaOptions, logger)
    {
        this.blobService          = blobService;
        this.validationService    = validationService;
        this.stageFailedProducer  = stageFailedProducer;
        this.metrics              = metrics;
        this.telemetry            = telemetry;
        this.cuId                 = cuId;
    }

    protected override string CuId        => cuId;
    protected override string StageName   => "RulesValidation";
    protected override string InputTopic  => topicNaming.RulesValidationTopic(CuId);
    protected override string OutputTopic => topicNaming.PublishingTopic(CuId);
    protected override string DlqTopic    => topicNaming.RulesValidationDlq(CuId);

    protected override async Task<BusinessRuleValidationPassedEvent?> ProcessAsync(
        SchemaValidationPassedEvent message,
        CancellationToken ct)
    {
        string? validationFilePath = null;
        string? localResultPath    = null;
        bool    succeeded          = false;

        try
        {
            // ResultFilePath now carries a pipeline-temp blob name — download to local temp first.
            localResultPath = await blobService.DownloadToTempFileAsync(message.ResultFilePath, ct).ConfigureAwait(false);
            string json   = await File.ReadAllTextAsync(localResultPath, ct).ConfigureAwait(false);
            // Deserialize as CanonicalPipelineResult — the type used by Prism.Pipeline.Validation
            // (formerly CanonicalAdapterResult in TruStage.Adaptor.Core).
            CanonicalPipelineResult result =
                JsonSerializer.Deserialize<CanonicalPipelineResult>(json, JsonOpts)
                ?? throw new InvalidOperationException(
                    $"Deserialized null CanonicalPipelineResult from {message.ResultFilePath}");

            DataSnapshot sourceSnapshot = new DataSnapshot
            {
                Stage            = DataSnapshot.Stages.Source,
                MemberCount      = result.Members.Count + result.Errors.Count,
                AccountCount     = result.Accounts.Count,
                LoanCount        = result.Loans.Count,
                TransactionCount = result.Transactions.Count,
                JointOwnerCount  = result.JointOwners.Count,
                MappingErrors    = result.Errors.Count,
            };

            Gate1And2Result gate = validationService.RunGate1And2(sourceSnapshot, result);
            lastDqBlocked = gate.ReadyForProdSnapshot.DqBlocked;

            List<string> failures = gate.Gate1.ConsistencyFailures
                .Concat(gate.Gate2.ConsistencyFailures)
                .Where(f => f.Severity == CheckSeverity.Error)
                .Select(f => $"[{f.CheckId}] {f.EntityType} {f.EntityKey}: {f.Message}")
                .Concat(gate.Gate1.CountGaps
                    .Where(g => g.Severity == GapSeverity.Error)
                    .Select(g => $"[CountGap:{g.EntityType}] {g.Message}"))
                .ToList();

            List<string> warnings = gate.Gate1.ConsistencyFailures
                .Concat(gate.Gate2.ConsistencyFailures)
                .Where(f => f.Severity == CheckSeverity.Warning)
                .Select(f => $"[{f.CheckId}] {f.EntityType} {f.EntityKey}: {f.Message}")
                .ToList();

            if (failures.Count > 0)
                warnings.AddRange(failures.Select(f => $"[HardFailure] {f}"));

            // Overwrite local result file with cleaned result, then re-upload to pipeline-temp.
            await File.WriteAllTextAsync(
                localResultPath!,
                JsonSerializer.Serialize(gate.CleanResult),
                ct).ConfigureAwait(false);
            await blobService.UploadAsync(message.ResultFilePath, localResultPath!, ct).ConfigureAwait(false);

            // Write validation sidecar to local temp then upload to pipeline-temp.
            string ingestionBatchId = result.Batch?.IngestionBatchId ?? message.BatchId.ToString();
            validationFilePath = Path.Combine(Path.GetTempPath(), $"{message.BatchId}.validation.json");
            string validationBlobName = $"pipeline-temp/{message.CorrelationId}/validation.json";

            await File.WriteAllTextAsync(
                validationFilePath,
                JsonSerializer.Serialize(new
                {
                    SourceSnapshot       = gate.Gate1.From,
                    TransformedSnapshot  = gate.TransformedSnapshot,
                    ReadyForProdSnapshot = gate.ReadyForProdSnapshot,
                    Gate1                = gate.Gate1,
                    Gate2                = gate.Gate2,
                    IngestionBatchId     = ingestionBatchId,
                    SourceFileName       = !string.IsNullOrEmpty(message.OriginalBlobName)
                        ? Path.GetFileName(message.OriginalBlobName)
                        : result.SourceFilePath,
                }),
                ct).ConfigureAwait(false);
            await blobService.UploadAsync(validationBlobName, validationFilePath, ct).ConfigureAwait(false);

            var vm = new ValidationMetrics
            {
                ValidationPassed        = failures.Count == 0,
                ValidationErrorsCount   = failures.Count,
                ValidationWarningsCount = warnings.Count,
                SchemaMatchScore        = failures.Count == 0 ? 100.0 : 50.0,
            };
            await telemetry.TrackValidationCompletedAsync(CuId, message.CorrelationId.ToString(), vm)
                .ConfigureAwait(false);

            succeeded = true;
            return new BusinessRuleValidationPassedEvent(
                CuId:               CuId,
                BatchId:            message.BatchId,
                ResultFilePath:     message.ResultFilePath,
                ValidationFilePath: validationBlobName,
                Warnings:           warnings.ToArray(),
                CorrelationId:      message.CorrelationId,
                OriginalBlobName:   message.OriginalBlobName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(
                ex,
                "[{Stage}] CU {CuId} batch {BatchId} CorrelationId={CorrelationId}: unhandled exception during rules validation",
                StageName, CuId, message.BatchId, message.CorrelationId);
            throw;
        }
        finally
        {
            TryDeleteFile(localResultPath);
            TryDeleteFile(validationFilePath);
        }
    }

    protected override async Task OnDlqAsync(SchemaValidationPassedEvent message, Exception lastException, CancellationToken ct)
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
        SchemaValidationPassedEvent input, BusinessRuleValidationPassedEvent? output,
        DateTimeOffset startedAt, DateTimeOffset completedAt,
        CancellationToken ct)
    {
        await metrics.UpdateBatchJourneyAsync(new BatchJourneyUpdate(
            CorrelationId:    input.CorrelationId,
            RecordsDropped:   lastDqBlocked > 0 ? lastDqBlocked : null,
            RulesValidatedAt: completedAt), ct).ConfigureAwait(false);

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
