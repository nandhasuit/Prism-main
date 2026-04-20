namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Records every inbound Azure Event Grid notification received by the Webhook service.
/// Provides end-to-end visibility from the moment a blob lands in storage through to
/// Kafka publication — the only pipeline stage that previously had zero SQL telemetry.
/// </summary>
public sealed class WebhookEventEntity
{
    public int             Id                   { get; set; }

    /// <summary>UTC timestamp when the HTTP request arrived at the webhook endpoint.</summary>
    public DateTimeOffset  ReceivedAt           { get; set; }

    /// <summary>
    /// The raw Event Grid eventType string.
    /// Known values: "Microsoft.EventGrid.SubscriptionValidationEvent",
    /// "Microsoft.Storage.BlobCreated", "Unknown".
    /// </summary>
    public string          EventType            { get; set; } = "";

    /// <summary>
    /// Processing outcome for this event.
    /// Values: "ValidationHandshake", "Accepted", "Skipped", "Error".
    /// </summary>
    public string          Status               { get; set; } = "";

    /// <summary>Credit union identifier extracted from the blob subject. Null for validation events.</summary>
    public string?         CuId                 { get; set; }

    /// <summary>Blob name parsed from the event subject. Null for validation events.</summary>
    public string?         BlobName             { get; set; }

    /// <summary>CorrelationId assigned to the BlobDiscoveredEvent published to Kafka. Null for non-BlobCreated events.</summary>
    public Guid?           CorrelationId        { get; set; }

    /// <summary>Exception message or parse error detail. Null on success.</summary>
    public string?         ErrorMessage         { get; set; }

    /// <summary>Wall-clock time from request arrival to response, in milliseconds.</summary>
    public long            ProcessingDurationMs { get; set; }
}
