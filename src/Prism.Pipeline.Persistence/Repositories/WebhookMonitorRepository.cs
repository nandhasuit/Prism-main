using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence.Repositories;

/// <summary>
/// Scoped implementation of <see cref="IWebhookMonitorRepository"/>.
/// Uses the ambient scoped <see cref="PipelineDbContext"/> — safe because the
/// webhook endpoint is an ASP.NET Core request handler (scoped lifetime).
/// </summary>
public sealed class WebhookMonitorRepository : IWebhookMonitorRepository
{
    private readonly PipelineDbContext db;

    public WebhookMonitorRepository(PipelineDbContext db) => this.db = db;

    /// <inheritdoc />
    public async Task RecordEventAsync(WebhookEventEntity webhookEvent, CancellationToken ct = default)
    {
        db.WebhookEvents.Add(webhookEvent);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> WasBlobRecentlyAcceptedAsync(string blobName, TimeSpan window, CancellationToken ct = default)
    {
        DateTimeOffset cutoff = DateTimeOffset.UtcNow - window;
        return await db.WebhookEvents
            .AnyAsync(e => e.BlobName == blobName
                        && e.Status == "Accepted"
                        && e.ReceivedAt >= cutoff, ct)
            .ConfigureAwait(false);
    }
}
