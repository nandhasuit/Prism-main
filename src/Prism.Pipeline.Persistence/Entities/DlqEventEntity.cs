namespace Prism.Pipeline.Persistence.Entities;

/// <summary>
/// Captures a message that was routed to a Dead Letter Queue after all retries were exhausted.
/// Consumed in real-time by <c>DlqMonitorService</c> from all DLQ topics.
/// </summary>
public sealed class DlqEventEntity
{
    public int             Id             { get; set; }
    public string          TopicName      { get; set; } = "";
    public string          StageName      { get; set; } = "";
    public string          CuId           { get; set; } = "";
    public Guid            CorrelationId  { get; set; }
    public string?         Payload        { get; set; }
    public DateTimeOffset  OccurredAt      { get; set; }
    public int             RecurrenceCount { get; set; } = 1;
}
