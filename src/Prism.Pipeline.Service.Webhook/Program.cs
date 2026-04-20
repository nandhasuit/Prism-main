using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Entities;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8080");

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddKafkaInfrastructure();
builder.Services.AddPipelinePersistence(builder.Configuration);

builder.Services
    .AddOptions<PipelineOptions>()
    .BindConfiguration(PipelineOptions.SectionName)
    .ValidateOnStart();

WebApplication app = builder.Build();

// Ensure kafka.WebhookEvents table exists — EnsureCreatedAsync in other pods only
// creates tables present when the DB was first initialised; new tables added later
// (like WebhookEvents) must be created explicitly here.
using (IServiceScope initScope = app.Services.CreateScope())
{
    PipelineDbContext db = initScope.ServiceProvider.GetRequiredService<PipelineDbContext>();
    await db.Database.ExecuteSqlRawAsync(@"
        IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                       WHERE TABLE_SCHEMA = 'kafka' AND TABLE_NAME = 'WebhookEvents')
        BEGIN
            CREATE TABLE kafka.WebhookEvents (
                Id                   INT IDENTITY PRIMARY KEY,
                ReceivedAt           DATETIMEOFFSET NOT NULL,
                EventType            NVARCHAR(200)  NOT NULL DEFAULT '',
                Status               NVARCHAR(50)   NOT NULL DEFAULT '',
                CuId                 NVARCHAR(100)  NULL,
                BlobName             NVARCHAR(1000) NULL,
                CorrelationId        UNIQUEIDENTIFIER NULL,
                ErrorMessage         NVARCHAR(MAX)  NULL,
                ProcessingDurationMs BIGINT         NOT NULL DEFAULT 0
            );
            CREATE INDEX IX_kafka_WebhookEvents_ReceivedAt
                ON kafka.WebhookEvents (ReceivedAt);
            CREATE INDEX IX_kafka_WebhookEvents_Status
                ON kafka.WebhookEvents (Status);
        END
    ").ConfigureAwait(false);
}

app.MapGet("/healthz", () => Results.Ok("healthy"));

// Two-layer dedup to prevent duplicate Kafka publishes:
//  1. eventIdCache — in-memory, keyed on Event Grid event id (stable across retries of same delivery)
//  2. DB check     — persistent, keyed on blob name; survives pod restarts (30-minute window)
ConcurrentDictionary<string, DateTimeOffset> eventIdCache = new(StringComparer.Ordinal);
TimeSpan eventIdTtl  = TimeSpan.FromMinutes(10);
TimeSpan blobNameTtl = TimeSpan.FromMinutes(30);

app.MapPost("/webhooks/blob-events", async (
    HttpRequest                         request,
    IKafkaProducer<BlobDiscoveredEvent> producer,
    ITopicNamingService                 topicNaming,
    IOptions<PipelineOptions>           pipelineOptions,
    IWebhookMonitorRepository           webhookMonitor,
    ILogger<Program>                    logger) =>
{
    Stopwatch sw = Stopwatch.StartNew();

    using StreamReader bodyReader = new StreamReader(request.Body);
    string rawBody = await bodyReader.ReadToEndAsync().ConfigureAwait(false);

    static string EscapeControlCharsInJsonStrings(string json)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder(json.Length);
        bool inString = false;
        bool escaped  = false;
        foreach (char ch in json)
        {
            if (escaped)                { sb.Append(ch); escaped = false; continue; }
            if (ch == '\\' && inString) { sb.Append(ch); escaped = true;  continue; }
            if (ch == '"')              { sb.Append(ch); inString = !inString; continue; }
            if (inString && ch < ' ')
            {
                sb.Append(ch switch { '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", _ => "" });
                continue;
            }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    JsonElement[]? events;
    try
    {
        events = JsonSerializer.Deserialize<JsonElement[]>(EscapeControlCharsInJsonStrings(rawBody));
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to parse Event Grid payload");
        try
        {
            await webhookMonitor.RecordEventAsync(new WebhookEventEntity
            {
                ReceivedAt           = DateTimeOffset.UtcNow,
                EventType            = "Unknown",
                Status               = "Error",
                ErrorMessage         = ex.Message,
                ProcessingDurationMs = sw.ElapsedMilliseconds
            }).ConfigureAwait(false);
        }
        catch (Exception telEx) { logger.LogWarning(telEx, "Webhook telemetry write failed"); }
        return Results.BadRequest();
    }

    if (events == null) return Results.BadRequest();

    foreach (JsonElement evt in events)
    {
        string? eventType = evt.GetProperty("eventType").GetString();

        if (eventType == "Microsoft.EventGrid.SubscriptionValidationEvent")
        {
            string? code = evt.GetProperty("data").GetProperty("validationCode").GetString();
            logger.LogInformation("Event Grid validation handshake received");

            try
            {
                await webhookMonitor.RecordEventAsync(new WebhookEventEntity
                {
                    ReceivedAt           = DateTimeOffset.UtcNow,
                    EventType            = eventType,
                    Status               = "ValidationHandshake",
                    ProcessingDurationMs = sw.ElapsedMilliseconds
                }).ConfigureAwait(false);
            }
            catch (Exception telEx) { logger.LogWarning(telEx, "Webhook telemetry write failed"); }

            return Results.Ok(new { validationResponse = code });
        }

        if (eventType == "Microsoft.Storage.BlobCreated")
        {
            string? subject = evt.GetProperty("subject").GetString();
            const string blobsMarker = "/blobs/";
            int blobsIndex = subject!.IndexOf(blobsMarker, StringComparison.Ordinal);
            string blobName = blobsIndex >= 0 ? subject[(blobsIndex + blobsMarker.Length)..] : Path.GetFileName(subject);
            string? fileName = Path.GetFileName(blobName);

            if (blobName.StartsWith("archive/", StringComparison.OrdinalIgnoreCase) ||
                blobName.StartsWith("pipeline-temp/", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogDebug("Ignoring internal blob {BlobName}", blobName);

                try
                {
                    await webhookMonitor.RecordEventAsync(new WebhookEventEntity
                    {
                        ReceivedAt           = DateTimeOffset.UtcNow,
                        EventType            = eventType,
                        Status               = "Skipped",
                        BlobName             = blobName,
                        ProcessingDurationMs = sw.ElapsedMilliseconds
                    }).ConfigureAwait(false);
                }
                catch (Exception telEx) { logger.LogWarning(telEx, "Webhook telemetry write failed"); }

                return Results.Ok();
            }

            // Layer 1: deduplicate by Event Grid event id (handles retries of the same delivery).
            string eventGridId = evt.TryGetProperty("id", out JsonElement idEl)
                ? idEl.GetString() ?? string.Empty
                : string.Empty;

            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (!string.IsNullOrEmpty(eventGridId))
            {
                DateTimeOffset firstSeen = eventIdCache.GetOrAdd(eventGridId, now);
                if (firstSeen != now && (now - firstSeen) < eventIdTtl)
                {
                    logger.LogInformation(
                        "Duplicate Event Grid event {EventGridId} for blob {BlobName} — already accepted at {FirstSeen}, skipping",
                        eventGridId, blobName, firstSeen);
                    return Results.Ok();
                }
            }

            // Layer 2: DB-backed dedup by blob name within a 30-minute window.
            // Survives pod restarts (unlike the in-memory cache). Prevents backlogged
            // Event Grid events from triggering the same file through the pipeline repeatedly.
            try
            {
                if (await webhookMonitor.WasBlobRecentlyAcceptedAsync(blobName, blobNameTtl).ConfigureAwait(false))
                {
                    logger.LogInformation(
                        "Blob {BlobName} already accepted within {TtlMinutes}-minute window — suppressing duplicate event",
                        blobName, (int)blobNameTtl.TotalMinutes);
                    return Results.Ok();
                }
            }
            catch (Exception dedupEx)
            {
                logger.LogWarning(dedupEx, "DB dedup check failed for blob {BlobName} — allowing event through", blobName);
                // Fall through: if DB is unavailable, allow the event through rather than dropping it
            }

            string cuId = pipelineOptions.Value.ActiveCuIds
                .FirstOrDefault(id => subject!.Contains(id, StringComparison.OrdinalIgnoreCase))
                ?? pipelineOptions.Value.ActiveCuIds.FirstOrDefault()
                ?? "unknown";

            logger.LogInformation(
                "BlobCreated event received. File={FileName} BlobName={BlobName} CuId={CuId}",
                fileName, blobName, cuId);

            Guid correlationId = Guid.NewGuid();
            BlobDiscoveredEvent blobEvent = new BlobDiscoveredEvent(
                CuId:          cuId,
                BlobUri:       blobName,
                FileName:      fileName!,
                DiscoveredAt:  DateTimeOffset.UtcNow,
                CorrelationId: correlationId);

            string topic = topicNaming.IngestionTopic(cuId);
            try
            {
                await producer.ProduceAsync(topic, blobEvent).ConfigureAwait(false);
                logger.LogInformation("Published BlobDiscoveredEvent to topic {Topic}", topic);
            }
            catch (Exception kafkaEx)
            {
                logger.LogError(kafkaEx, "Failed to publish BlobDiscoveredEvent to Kafka topic {Topic}", topic);
                // Remove from event-id cache so Event Grid retries can succeed after Kafka recovers
                eventIdCache.TryRemove(eventGridId, out _);
                return Results.StatusCode(503);
            }

            try
            {
                await webhookMonitor.RecordEventAsync(new WebhookEventEntity
                {
                    ReceivedAt           = DateTimeOffset.UtcNow,
                    EventType            = eventType,
                    Status               = "Accepted",
                    CuId                 = cuId,
                    BlobName             = blobName,
                    CorrelationId        = correlationId,
                    ProcessingDurationMs = sw.ElapsedMilliseconds
                }).ConfigureAwait(false);
            }
            catch (Exception telEx) { logger.LogWarning(telEx, "Webhook telemetry write failed"); }
        }
    }
    return Results.Ok();
});

await app.RunAsync().ConfigureAwait(false);
