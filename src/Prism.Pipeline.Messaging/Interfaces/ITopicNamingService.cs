namespace Prism.Pipeline.Messaging.Interfaces;

/// <summary>
/// Resolves Kafka topic and dead-letter-queue (DLQ) names for each stage of the
/// credit union data ingestion pipeline.
/// Implementations apply a consistent naming convention so that producers and consumers
/// always agree on topic names across services.
/// </summary>
public interface ITopicNamingService
{
    /// <summary>Returns the main topic name for the ingestion (blob download) stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string IngestionTopic(string cuId);

    /// <summary>Returns the main topic name for the transform stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string TransformTopic(string cuId);

    /// <summary>Returns the main topic name for the schema validation stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string SchemaValidationTopic(string cuId);

    /// <summary>Returns the main topic name for the business rules validation stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string RulesValidationTopic(string cuId);

    /// <summary>Returns the main topic name for the publishing (persistence) stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string PublishingTopic(string cuId);

    /// <summary>Returns the dead-letter-queue topic name for the ingestion stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string IngestionDlq(string cuId);

    /// <summary>Returns the dead-letter-queue topic name for the transform stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string TransformDlq(string cuId);

    /// <summary>Returns the dead-letter-queue topic name for the schema validation stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string SchemaValidationDlq(string cuId);

    /// <summary>Returns the dead-letter-queue topic name for the business rules validation stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string RulesValidationDlq(string cuId);

    /// <summary>Returns the dead-letter-queue topic name for the publishing stage.</summary>
    /// <param name="cuId">Identifier of the credit union.</param>
    string PublishingDlq(string cuId);
}
