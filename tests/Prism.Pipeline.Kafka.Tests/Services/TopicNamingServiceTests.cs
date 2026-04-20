using Prism.Pipeline.Kafka.Services;

namespace Prism.Pipeline.Kafka.Tests.Services;

public sealed class TopicNamingServiceTests
{
    private readonly TopicNamingService _service = new();
    private const string CuId = "CreditUnionA";

    [Fact]
    public void IngestionTopic_ReturnsSanitizedName_WithIngestionListenerSuffix()
    {
        // Arrange / Act
        string result = _service.IngestionTopic(CuId);

        // Assert
        result.Should().Be("credituniona_ingestion_listener");
    }

    [Fact]
    public void TransformTopic_ReturnsSanitizedName_WithTransformListenerSuffix()
    {
        // Arrange / Act
        string result = _service.TransformTopic(CuId);

        // Assert
        result.Should().Be("credituniona_transform_listener");
    }

    [Fact]
    public void SchemaValidationTopic_ReturnsSanitizedName_WithSchemaValidationListenerSuffix()
    {
        // Arrange / Act
        string result = _service.SchemaValidationTopic(CuId);

        // Assert
        result.Should().Be("credituniona_schema_validation_listener");
    }

    [Fact]
    public void RulesValidationTopic_ReturnsSanitizedName_WithRulesValidationListenerSuffix()
    {
        // Arrange / Act
        string result = _service.RulesValidationTopic(CuId);

        // Assert
        result.Should().Be("credituniona_rules_validation_listener");
    }

    [Fact]
    public void PublishingTopic_ReturnsSanitizedName_WithPublishingListenerSuffix()
    {
        // Arrange / Act
        string result = _service.PublishingTopic(CuId);

        // Assert
        result.Should().Be("credituniona_publishing_listener");
    }

    [Fact]
    public void IngestionDlq_ReturnsSanitizedName_WithIngestionDlqSuffix()
    {
        // Arrange / Act
        string result = _service.IngestionDlq(CuId);

        // Assert
        result.Should().Be("credituniona_ingestion_dlq");
    }

    [Fact]
    public void TransformDlq_ReturnsSanitizedName_WithTransformDlqSuffix()
    {
        // Arrange / Act
        string result = _service.TransformDlq(CuId);

        // Assert
        result.Should().Be("credituniona_transform_dlq");
    }

    [Fact]
    public void SchemaValidationDlq_ReturnsSanitizedName_WithSchemaValidationDlqSuffix()
    {
        // Arrange / Act
        string result = _service.SchemaValidationDlq(CuId);

        // Assert
        result.Should().Be("credituniona_schema_validation_dlq");
    }

    [Fact]
    public void RulesValidationDlq_ReturnsSanitizedName_WithRulesValidationDlqSuffix()
    {
        // Arrange / Act
        string result = _service.RulesValidationDlq(CuId);

        // Assert
        result.Should().Be("credituniona_rules_validation_dlq");
    }

    [Fact]
    public void PublishingDlq_ReturnsSanitizedName_WithPublishingDlqSuffix()
    {
        // Arrange / Act
        string result = _service.PublishingDlq(CuId);

        // Assert
        result.Should().Be("credituniona_publishing_dlq");
    }

    [Fact]
    public void AllTopicMethods_UppercaseCuId_LowerCasedInResult()
    {
        // Arrange
        string upperCuId = "CREDITUNIONA";

        // Act
        string ingestion = _service.IngestionTopic(upperCuId);
        string transform = _service.TransformTopic(upperCuId);
        string schema = _service.SchemaValidationTopic(upperCuId);
        string rules = _service.RulesValidationTopic(upperCuId);
        string publishing = _service.PublishingTopic(upperCuId);

        // Assert
        ingestion.Should().StartWith("credituniona");
        transform.Should().StartWith("credituniona");
        schema.Should().StartWith("credituniona");
        rules.Should().StartWith("credituniona");
        publishing.Should().StartWith("credituniona");
    }

    [Fact]
    public void AllTopicMethods_SpecialCharacters_ReplacedWithUnderscore()
    {
        // Arrange
        string cuIdWithSpecialChars = "Credit-Union.A";

        // Act
        string ingestion = _service.IngestionTopic(cuIdWithSpecialChars);
        string transform = _service.TransformTopic(cuIdWithSpecialChars);
        string schema = _service.SchemaValidationTopic(cuIdWithSpecialChars);
        string rules = _service.RulesValidationTopic(cuIdWithSpecialChars);
        string publishing = _service.PublishingTopic(cuIdWithSpecialChars);

        // Assert
        ingestion.Should().StartWith("credit_union_a");
        transform.Should().StartWith("credit_union_a");
        schema.Should().StartWith("credit_union_a");
        rules.Should().StartWith("credit_union_a");
        publishing.Should().StartWith("credit_union_a");
    }
}
