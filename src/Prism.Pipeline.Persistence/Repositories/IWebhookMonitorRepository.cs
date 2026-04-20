using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Writes webhook telemetry rows to <c>kafka.WebhookEvents</c>.
/// Registered as scoped — one instance per HTTP request.
/// </summary>
public interface IWebhookMonitorRepository
{
    /// <summary>
    /// Persists a single webhook event record.
    /// Fire-and-forget failures should be caught by the caller; a telemetry write
    /// must never block or fail the HTTP response back to Event Grid.
    /// </summary>
    Task RecordEventAsync(WebhookEventEntity webhookEvent, CancellationToken ct = default);

    /// <summary>
    /// Returns true if a blob with this name was already accepted (Status = "Accepted")
    /// within the given time window. Used to deduplicate Event Grid delivery bursts
    /// that survive pod restarts (in-memory cache would be cleared on restart).
    /// </summary>
    Task<bool> WasBlobRecentlyAcceptedAsync(string blobName, TimeSpan window, CancellationToken ct = default);
}
