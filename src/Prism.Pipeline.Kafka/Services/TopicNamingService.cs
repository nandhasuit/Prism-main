using System.Text.RegularExpressions;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka.Services;

/// <summary>
/// Derives Kafka topic and DLQ names from a credit union identifier using a
/// consistent lowercase, underscore-delimited naming convention.
/// </summary>
public sealed class TopicNamingService : ITopicNamingService
{
    private static readonly Regex NonAlphanumeric = new(@"[^a-z0-9]", RegexOptions.Compiled);

    /// <summary>Sanitizes a credit union ID to a safe Kafka topic segment.</summary>
    private static string Sanitize(string cuId) =>
        NonAlphanumeric.Replace(cuId.ToLowerInvariant(), "_");

    /// <inheritdoc />
    public string IngestionTopic(string cuId) => $"{Sanitize(cuId)}_ingestion_listener";

    /// <inheritdoc />
    public string TransformTopic(string cuId) => $"{Sanitize(cuId)}_transform_listener";

    /// <inheritdoc />
    public string SchemaValidationTopic(string cuId) => $"{Sanitize(cuId)}_schema_validation_listener";

    /// <inheritdoc />
    public string RulesValidationTopic(string cuId) => $"{Sanitize(cuId)}_rules_validation_listener";

    /// <inheritdoc />
    public string PublishingTopic(string cuId) => $"{Sanitize(cuId)}_publishing_listener";

    /// <inheritdoc />
    public string IngestionDlq(string cuId) => $"{Sanitize(cuId)}_ingestion_dlq";

    /// <inheritdoc />
    public string TransformDlq(string cuId) => $"{Sanitize(cuId)}_transform_dlq";

    /// <inheritdoc />
    public string SchemaValidationDlq(string cuId) => $"{Sanitize(cuId)}_schema_validation_dlq";

    /// <inheritdoc />
    public string RulesValidationDlq(string cuId) => $"{Sanitize(cuId)}_rules_validation_dlq";

    /// <inheritdoc />
    public string PublishingDlq(string cuId) => $"{Sanitize(cuId)}_publishing_dlq";
}
