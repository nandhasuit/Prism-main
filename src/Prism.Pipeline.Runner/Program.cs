using System.Text.Json;
using Prism.Pipeline.Observability;
using Prism.Pipeline.Observability.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Extensions;
using Prism.Pipeline.Core.Infrastructure;
using Prism.Pipeline.AlphaCccu.Extensions;
using Prism.Pipeline.CreditUnionJson.Extensions;
using Prism.Pipeline.SIGMA_CCCU.Extensions;
using Prism.Pipeline.DELTA_CU.Extensions;
using Prism.Pipeline.OmegaFcu.Extensions;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Kafka.Services;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Validation;
using Prism.Pipeline.Validation.Extensions;

const int HttpPort = 8080;

// ── Web application builder ──────────────────────────────────────────────────────
// CreateBuilder wires the default configuration sources automatically:
//   appsettings.json → appsettings.{DOTNET_ENVIRONMENT}.json → environment variables
// Secrets and env-specific overrides live in appsettings.Development.json (gitignored)
// or are injected as environment variables in CI/CD and production.
// WebApplication.CreateBuilder is used instead of Host.CreateApplicationBuilder so we
// can expose HTTP endpoints for the Azure Event Grid webhook and Kubernetes health probes.
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{HttpPort}");
// ── Logging ─────────────────────────────────────────────────────────────────────
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// ── Core infrastructure ─────────────────────────────────────────────────────────
// File readers, FileReaderFactory, IFileStreamProvider, BlobStorageOptions validator
builder.Services.AddPipelineCore();

// Canonical pipelines — one per credit union format
builder.Services.AddCreditUnionJson(builder.Configuration);
builder.Services.AddAlphaCccu(builder.Configuration);
builder.Services.AddSigmaCccu(builder.Configuration);
builder.Services.AddDeltaCu(builder.Configuration);
builder.Services.AddOmegaFcu(builder.Configuration);

// EF Core DbContexts + IPipelineResultRepository + ICanonicalRepository + IPipelineValidationRepository
builder.Services.AddPipelinePersistence(builder.Configuration);

// Gate 1/2/3 validation orchestration (IPipelineValidationService)
builder.Services.AddPipelineValidation();

// ── Prism.Pipeline.Observability ─────────────────────────────────────────────
// Registers IPipelineTelemetryService. Reads all settings from the
// "Prism:Pipeline:Observability" config section (appsettings.json / env vars).
// Key settings to override in appsettings.Development.json:
//   Prism:Pipeline:Observability:HttpEndpoint  → dashboard POST /api/telemetry/events URL
//   Prism:Pipeline:Observability:AdapterId     → logical pipeline name
builder.Services.AddPipelineObservability(builder.Configuration);

// ── Blob storage ─────────────────────────────────────────────────────────────────
// 12-Factor III: BlobStorage:ConnectionString / BlobStorage:AccountUri come from env vars
builder.Services.Configure<BlobStorageOptions>(
    builder.Configuration.GetSection(BlobStorageOptions.SectionName));
builder.Services.AddSingleton<IBlobStorageService, AzureBlobStorageService>();

// ── Kafka infrastructure ─────────────────────────────────────────────────────────
// Registers: KafkaOptions (validated at start), ITopicNamingService,
//            TopicProvisioningService, IKafkaProducer<> (open-generic transient)
builder.Services.AddKafkaInfrastructure();

// ── Pipeline options ─────────────────────────────────────────────────────────────
// Pipeline:ActiveCuIds drives the per-CU listener registrations and the webhook
// cuId routing logic. Changes require an application restart to take effect.
builder.Services
    .AddOptions<PipelineOptions>()
    .BindConfiguration(PipelineOptions.SectionName)
    .ValidateOnStart();

// Read ActiveCuIds at startup so we can register one set of listeners per CU.
// Changes to this list require an application restart to take effect.
string[] activeCuIds = builder.Configuration
    .GetSection("Pipeline:ActiveCuIds")
    .GetChildren()
    .Select(s => s.Value ?? string.Empty)
    .Where(v => !string.IsNullOrEmpty(v))
    .ToArray();

// ── Per-CU pipeline listeners ────────────────────────────────────────────────────
// For each active credit union we register five BackgroundService listeners that form
// a Kafka-driven pipeline:
//
//   BlobDiscoveredEvent
//       → [IngestionListener]   → BlobDownloadCompletedEvent
//       → [TransformListener]   → TransformCompletedEvent
//       → [SchemaValidationListener] → SchemaValidationPassedEvent
//       → [RulesValidationListener]  → BusinessRuleValidationPassedEvent
//       → [PublishingListener]  → (terminal, no output topic)
//
// Each listener is constructed with factory overloads so the per-CU `cuId` string
// can be captured at registration time. KafkaConsumer<T> is constructed manually
// (not via DI) because it requires a per-instance consumer group ID string.

foreach (string cuId in activeCuIds)
{
    // Local capture required — foreach variable is shared across all lambda iterations
    string capturedCuId = cuId;

    // ── Stage 1: Ingestion ──────────────────────────────────────────────────────
    // Consumes BlobDiscoveredEvent, downloads blob to a temp file,
    // produces BlobDownloadCompletedEvent to the transform topic.
    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId   = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-ingestion";

        return new IngestionListener(
            consumer:             new KafkaConsumer<BlobDiscoveredEvent>(
                                      kafkaOpts, groupId,
                                      sp.GetRequiredService<ILogger<KafkaConsumer<BlobDiscoveredEvent>>>()),
            producer:             sp.GetRequiredService<IKafkaProducer<BlobDownloadCompletedEvent>>(),
            dlqProducer:          sp.GetRequiredService<IKafkaProducer<BlobDiscoveredEvent>>(),
            topicNaming:          sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:         kafkaOpts,
            logger:               sp.GetRequiredService<ILogger<IngestionListener>>(),
            blobService:          sp.GetRequiredService<IBlobStorageService>(),
            stageFailedProducer:  sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:              sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:            sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                 capturedCuId);
    }));

    // ── Stage 2: Transform ──────────────────────────────────────────────────────
    // Runs ICanonicalPipeline.ProcessFileAsync, publishes per-member error events,
    // aborts the batch if the error rate exceeds BatchAbortThresholdPercent,
    // otherwise serialises the result to a temp JSON file and produces TransformCompletedEvent.
    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId   = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-transform";

        return new TransformListener(
            consumer:             new KafkaConsumer<BlobDownloadCompletedEvent>(
                                      kafkaOpts, groupId,
                                      sp.GetRequiredService<ILogger<KafkaConsumer<BlobDownloadCompletedEvent>>>()),
            producer:             sp.GetRequiredService<IKafkaProducer<TransformCompletedEvent>>(),
            dlqProducer:          sp.GetRequiredService<IKafkaProducer<BlobDownloadCompletedEvent>>(),
            topicNaming:          sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:         kafkaOpts,
            logger:               sp.GetRequiredService<ILogger<TransformListener>>(),
            pipelines:             sp.GetServices<ICanonicalPipeline>(),
            blobService:          sp.GetRequiredService<IBlobStorageService>(),
            pipelineOptions:      sp.GetRequiredService<IOptions<PipelineOptions>>(),
            memberFailedProducer: sp.GetRequiredService<IKafkaProducer<MemberTransformFailedEvent>>(),
            batchAbortedProducer: sp.GetRequiredService<IKafkaProducer<BatchAbortedEvent>>(),
            stageFailedProducer:  sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:              sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:            sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                 capturedCuId);
    }));

    // ── Stage 3: Schema validation ──────────────────────────────────────────────
    // Validates structural integrity (required fields, non-empty member list).
    // On failure, publishes SchemaValidationFailedEvent to DLQ and halts the batch.
    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId   = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-schema";

        return new SchemaValidationListener(
            consumer:       new KafkaConsumer<TransformCompletedEvent>(
                                kafkaOpts, groupId,
                                sp.GetRequiredService<ILogger<KafkaConsumer<TransformCompletedEvent>>>()),
            producer:       sp.GetRequiredService<IKafkaProducer<SchemaValidationPassedEvent>>(),
            dlqProducer:    sp.GetRequiredService<IKafkaProducer<TransformCompletedEvent>>(),
            topicNaming:    sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:   kafkaOpts,
            logger:         sp.GetRequiredService<ILogger<SchemaValidationListener>>(),
            blobService:    sp.GetRequiredService<IBlobStorageService>(),
            failedProducer: sp.GetRequiredService<IKafkaProducer<SchemaValidationFailedEvent>>(),
            metrics:        sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:      sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:           capturedCuId);
    }));

    // ── Stage 4: Business rules validation ──────────────────────────────────────
    // Checks duplicate member IDs and account coverage.
    // Hard failures strip bad records from CleanResult but do not halt the batch —
    // clean records continue to Publishing and failures are surfaced as warnings.
    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId   = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-rules";

        return new RulesValidationListener(
            consumer:             new KafkaConsumer<SchemaValidationPassedEvent>(
                                      kafkaOpts, groupId,
                                      sp.GetRequiredService<ILogger<KafkaConsumer<SchemaValidationPassedEvent>>>()),
            producer:             sp.GetRequiredService<IKafkaProducer<BusinessRuleValidationPassedEvent>>(),
            dlqProducer:          sp.GetRequiredService<IKafkaProducer<SchemaValidationPassedEvent>>(),
            topicNaming:          sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:         kafkaOpts,
            logger:               sp.GetRequiredService<ILogger<RulesValidationListener>>(),
            blobService:          sp.GetRequiredService<IBlobStorageService>(),
            validationService:    sp.GetRequiredService<IPipelineValidationService>(),
            stageFailedProducer:  sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:              sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:            sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                 capturedCuId);
    }));

    // ── Stage 5: Publishing ─────────────────────────────────────────────────────
    // Persists the canonical result to SQL via ICanonicalRepository, archives the
    // source blob, and deletes the temp result file. Terminal stage — returns null
    // so no downstream produce call is made.
    //
    // ICanonicalRepository is scoped. A long-lived scope is created here so the
    // BackgroundService can hold a repository reference for its lifetime.
    // For high-throughput scenarios, consider injecting IServiceScopeFactory and
    // creating a per-message scope inside ProcessAsync instead.
    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId   = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-publishing";
        IServiceScope scope     = sp.CreateScope();

        return new PublishingListener(
            consumer:             new KafkaConsumer<BusinessRuleValidationPassedEvent>(
                                      kafkaOpts, groupId,
                                      sp.GetRequiredService<ILogger<KafkaConsumer<BusinessRuleValidationPassedEvent>>>()),
            producer:             sp.GetRequiredService<IKafkaProducer<PublishCompletedEvent>>(),
            dlqProducer:          sp.GetRequiredService<IKafkaProducer<BusinessRuleValidationPassedEvent>>(),
            topicNaming:          sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:         kafkaOpts,
            logger:               sp.GetRequiredService<ILogger<PublishingListener>>(),
            repository:           scope.ServiceProvider.GetRequiredService<ICanonicalRepository>(),
            blobService:          sp.GetRequiredService<IBlobStorageService>(),
            validationService:    sp.GetRequiredService<IPipelineValidationService>(),
            validationRepo:       scope.ServiceProvider.GetRequiredService<IPipelineValidationRepository>(),
            stageFailedProducer:  sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:              sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:            sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                 capturedCuId);
    }));
}

// ── Kafka metrics & DLQ monitor ──────────────────────────────────────────────────
// Topic lists are computed inside the factory so we use the real runtime IServiceProvider
// rather than calling BuildServiceProvider() which creates a second singleton scope.
builder.Services.AddHostedService(sp =>
{
    ITopicNamingService naming = sp.GetRequiredService<ITopicNamingService>();
    List<string> allTopics = activeCuIds.SelectMany(id => new[]
    {
        naming.IngestionTopic(id),        naming.TransformTopic(id),
        naming.SchemaValidationTopic(id), naming.RulesValidationTopic(id),
        naming.PublishingTopic(id),
        naming.IngestionDlq(id),          naming.TransformDlq(id),
        naming.SchemaValidationDlq(id),   naming.RulesValidationDlq(id),
        naming.PublishingDlq(id),
    }).ToList();

    return new KafkaMetricsCollectorService(
        sp.GetRequiredService<IOptions<KafkaOptions>>(),
        allTopics,
        sp.GetRequiredService<IKafkaMetricsRepository>(),
        sp.GetRequiredService<ILogger<KafkaMetricsCollectorService>>());
});

builder.Services.AddHostedService(sp =>
{
    ITopicNamingService naming    = sp.GetRequiredService<ITopicNamingService>();
    List<string> dlqTopics = activeCuIds.SelectMany(id => new[]
    {
        naming.IngestionDlq(id),        naming.TransformDlq(id),
        naming.SchemaValidationDlq(id), naming.RulesValidationDlq(id),
        naming.PublishingDlq(id),
    }).ToList();

    return new DlqMonitorService(
        sp.GetRequiredService<IOptions<KafkaOptions>>(),
        dlqTopics,
        sp.GetRequiredService<IKafkaMetricsRepository>(),
        sp.GetRequiredService<ILogger<DlqMonitorService>>());
});

// ── Build ────────────────────────────────────────────────────────────────────────
WebApplication app = builder.Build();

// ── Ensure DB tables exist ────────────────────────────────────────────────────────
// EnsureCreatedAsync creates the schema on a brand-new database.
// The kafka.* tables are created via raw SQL if they don't exist yet —
// this handles both fresh installs and upgrades from older versions.
using (IServiceScope scope = app.Services.CreateScope())
{
    PipelineDbContext db = scope.ServiceProvider.GetRequiredService<PipelineDbContext>();
    await db.Database.EnsureCreatedAsync().ConfigureAwait(false);

    await db.Database.ExecuteSqlRawAsync(@"
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = 'kafka')
            EXEC('CREATE SCHEMA kafka');

        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'TopicOffsets')
        CREATE TABLE kafka.TopicOffsets (
            Id             INT IDENTITY PRIMARY KEY,
            CollectedAt    DATETIMEOFFSET NOT NULL,
            TopicName      NVARCHAR(300) NOT NULL,
            PartitionId    INT NOT NULL,
            EarliestOffset BIGINT NOT NULL,
            LatestOffset   BIGINT NOT NULL
        );

        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'ConsumerGroupLags')
        CREATE TABLE kafka.ConsumerGroupLags (
            Id              INT IDENTITY PRIMARY KEY,
            CollectedAt     DATETIMEOFFSET NOT NULL,
            GroupId         NVARCHAR(300) NOT NULL,
            GroupState      NVARCHAR(50) NOT NULL,
            TopicName       NVARCHAR(300) NOT NULL,
            PartitionId     INT NOT NULL,
            CommittedOffset BIGINT NOT NULL,
            LatestOffset    BIGINT NOT NULL,
            Lag             BIGINT NOT NULL
        );

        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'PipelineStageTimings')
        CREATE TABLE kafka.PipelineStageTimings (
            Id            INT IDENTITY PRIMARY KEY,
            CorrelationId UNIQUEIDENTIFIER NOT NULL,
            CuId          NVARCHAR(100) NOT NULL,
            StageName     NVARCHAR(100) NOT NULL,
            StartedAt     DATETIMEOFFSET NOT NULL,
            CompletedAt   DATETIMEOFFSET NOT NULL,
            DurationMs    BIGINT NOT NULL
        );

        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'DlqEvents')
        CREATE TABLE kafka.DlqEvents (
            Id            INT IDENTITY PRIMARY KEY,
            TopicName     NVARCHAR(300) NOT NULL,
            StageName     NVARCHAR(100) NOT NULL,
            CuId          NVARCHAR(100) NOT NULL,
            CorrelationId UNIQUEIDENTIFIER NOT NULL,
            Payload       NVARCHAR(MAX) NULL,
            OccurredAt    DATETIMEOFFSET NOT NULL
        );

        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'BatchJourneys')
        CREATE TABLE kafka.BatchJourneys (
            Id                INT IDENTITY PRIMARY KEY,
            CorrelationId     UNIQUEIDENTIFIER NOT NULL,
            BatchId           UNIQUEIDENTIFIER NULL,
            CuId              NVARCHAR(100) NOT NULL,
            BlobName          NVARCHAR(1000) NOT NULL,
            FinalStatus       NVARCHAR(50) NOT NULL DEFAULT 'InProgress',
            IngestedAt        DATETIMEOFFSET NOT NULL,
            TransformedAt     DATETIMEOFFSET NULL,
            SchemaValidatedAt DATETIMEOFFSET NULL,
            RulesValidatedAt  DATETIMEOFFSET NULL,
            PublishedAt       DATETIMEOFFSET NULL,
            RecordsIn         INT NULL,
            RecordsDropped    INT NULL,
            RecordsOut        INT NULL,
            TotalDurationMs   BIGINT NULL,
            CONSTRAINT UQ_BatchJourneys_CorrelationId UNIQUE (CorrelationId)
        );
    ").ConfigureAwait(false);
}

// ── Provision Kafka topics before listeners begin consuming ───────────────────────
// Topics are provisioned via ApplicationStarted so the host and DI container are
// fully initialised before we open an AdminClient connection to the broker.
// ApplicationStarted callbacks cannot be async; the task is fired without awaiting —
// provisioning is idempotent so a brief race with listener startup is safe.
IHostApplicationLifetime appLifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

appLifetime.ApplicationStarted.Register(() =>
{
    if (activeCuIds.Length == 0) return;

    TopicProvisioningService provisioner = app.Services.GetRequiredService<TopicProvisioningService>();
    _ = provisioner.ProvisionAsync(activeCuIds, appLifetime.ApplicationStopping);
});

app.MapGet("/healthz", () => Results.Ok("healthy"));

app.MapPost("/webhooks/blob-events", async (
    HttpRequest                          request,
    IKafkaProducer<BlobDiscoveredEvent>  producer,
    ITopicNamingService                  topicNaming,
    IOptions<PipelineOptions>            pipelineOptions,
    ILogger<Program>                     logger) =>
{
    // Read as raw string first so we can sanitize before parsing.
    // System.Text.Json strictly rejects unescaped control characters (e.g. literal \n, \r)
    // inside JSON string values. Event Grid occasionally sends payloads where a field value
    // (e.g. a blob path or validation URL) contains such characters.
    using StreamReader bodyReader = new StreamReader(request.Body);
    string rawBody = await bodyReader.ReadToEndAsync().ConfigureAwait(false);

    // Escape any literal control characters that appear inside JSON string values.
    static string EscapeControlCharsInJsonStrings(string json)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder(json.Length);
        bool inString = false;
        bool escaped  = false;
        foreach (char ch in json)
        {
            if (escaped)                       { sb.Append(ch); escaped = false; continue; }
            if (ch == '\\' && inString)        { sb.Append(ch); escaped = true;  continue; }
            if (ch == '"')                     { sb.Append(ch); inString = !inString; continue; }
            if (inString && ch < ' ')
            {
                sb.Append(ch switch { '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", _ => "" });
                continue;
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    JsonElement[]? events = JsonSerializer.Deserialize<JsonElement[]>(EscapeControlCharsInJsonStrings(rawBody));
    if (events == null) return Results.BadRequest();

    foreach (JsonElement evt in events)
    {
        string? eventType = evt.GetProperty("eventType").GetString();

        // Azure Event Grid handshake — MUST respond to this or subscription fails
        if (eventType == "Microsoft.EventGrid.SubscriptionValidationEvent")
        {
            string? code = evt.GetProperty("data")
                          .GetProperty("validationCode")
                          .GetString();
            logger.LogInformation("Event Grid validation handshake received");
            return Results.Ok(new { validationResponse = code });
        }

        if (eventType == "Microsoft.Storage.BlobCreated")
        {
            string? subject  = evt.GetProperty("subject").GetString();
            // subject format: /blobServices/default/containers/{container}/blobs/{blobName}
            // Extract everything after "/blobs/" as the blob name (preserves folder paths like CreditUnionJson/file.json)
            const string blobsMarker = "/blobs/";
            int blobsIndex = subject!.IndexOf(blobsMarker, StringComparison.Ordinal);
            string blobName   = blobsIndex >= 0 ? subject[(blobsIndex + blobsMarker.Length)..] : Path.GetFileName(subject);
            string? fileName   = Path.GetFileName(blobName);

            // Ignore blobs in the archive/ prefix — these are already-processed files moved by ArchiveBlobAsync.
            // Without this guard, archiving triggers a new BlobCreated event → infinite pipeline loop.
            if (blobName.StartsWith("archive/", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogDebug("Ignoring archived blob {BlobName}", blobName);
                return Results.Ok();
            }

            // Match blob to a CuId by checking if any ActiveCuId appears in the subject
            string cuId = pipelineOptions.Value.ActiveCuIds
                .FirstOrDefault(id =>
                    subject!.Contains(id, StringComparison.OrdinalIgnoreCase))
                ?? pipelineOptions.Value.ActiveCuIds.FirstOrDefault()
                ?? "unknown";

            logger.LogInformation(
                "BlobCreated event received. File={FileName} BlobName={BlobName} CuId={CuId}",
                fileName, blobName, cuId);

            BlobDiscoveredEvent blobEvent = new BlobDiscoveredEvent(
                CuId:          cuId,
                BlobUri:       blobName,   // relative path within container, not full URL
                FileName:      fileName!,
                DiscoveredAt:  DateTimeOffset.UtcNow,
                CorrelationId: Guid.NewGuid());

            string topic = topicNaming.IngestionTopic(cuId);
            await producer.ProduceAsync(topic, blobEvent).ConfigureAwait(false);

            logger.LogInformation(
                "Published BlobDiscoveredEvent to topic {Topic}", topic);
        }
    }
    return Results.Ok();
});

await app.RunAsync().ConfigureAwait(false);
