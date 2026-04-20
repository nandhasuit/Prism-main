using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Listeners;

public sealed class BlobPollerService : BackgroundService
{
    private readonly IBlobStorageService blobService;
    private readonly IKafkaProducer<BlobDiscoveredEvent> producer;
    private readonly ITopicNamingService topicNaming;
    private readonly PipelineOptions options;
    private readonly ILogger<BlobPollerService> logger;

    // Tracks blobs already queued in this process lifetime.
    // Key = blobName, Value = time first queued.
    // Entries expire after 2 hours — enough to cover the full pipeline run.
    // If the pod restarts the blob will be re-queued once (acceptable).
    private readonly ConcurrentDictionary<string, DateTimeOffset> _queuedBlobs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan QueuedBlobTtl = TimeSpan.FromHours(2);

    public BlobPollerService(
        IBlobStorageService blobService,
        IKafkaProducer<BlobDiscoveredEvent> producer,
        ITopicNamingService topicNaming,
        IOptions<PipelineOptions> options,
        ILogger<BlobPollerService> logger)
    {
        this.blobService  = blobService;
        this.producer     = producer;
        this.topicNaming  = topicNaming;
        this.options      = options.Value;
        this.logger       = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        logger.LogInformation(
            "[BlobPoller] Started. Polling {Count} CU(s) every {Ms} ms.",
            options.ActiveCuIds.Count, options.PollIntervalMs);

        while (!ct.IsCancellationRequested)
        {
            // Evict expired entries from the dedup cache
            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (string key in _queuedBlobs.Keys)
            {
                if (_queuedBlobs.TryGetValue(key, out DateTimeOffset queuedAt) &&
                    (now - queuedAt) >= QueuedBlobTtl)
                {
                    _queuedBlobs.TryRemove(key, out _);
                }
            }

            foreach (string cuId in options.ActiveCuIds)
            {
                try
                {
                    IReadOnlyList<string> blobs = await blobService.ListBlobsAsync($"{cuId}/", ct).ConfigureAwait(false);

                    int queued = 0;
                    foreach (string blobName in blobs)
                    {
                        // Skip blobs already queued in this session
                        if (!_queuedBlobs.TryAdd(blobName, DateTimeOffset.UtcNow))
                        {
                            logger.LogDebug(
                                "[BlobPoller] CU {CuId}: skipping already-queued blob {BlobName}", cuId, blobName);
                            continue;
                        }

                        await producer.ProduceAsync(
                            topicNaming.IngestionTopic(cuId),
                            new BlobDiscoveredEvent(
                                CuId:          cuId,
                                BlobUri:       blobName,
                                FileName:      Path.GetFileName(blobName),
                                DiscoveredAt:  DateTimeOffset.UtcNow,
                                CorrelationId: Guid.NewGuid())).ConfigureAwait(false);
                        queued++;
                    }

                    logger.LogInformation(
                        "[BlobPoller] Queued {Count} blob(s) for CU {CuId} ({Skipped} already in-flight)",
                        queued, cuId, blobs.Count - queued);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "[BlobPoller] Failed to poll blobs for CU {CuId}", cuId);
                }
            }

            await Task.Delay(options.PollIntervalMs, ct).ConfigureAwait(false);
        }
    }
}
