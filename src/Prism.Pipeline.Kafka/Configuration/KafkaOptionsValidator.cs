using Microsoft.Extensions.Options;

namespace Prism.Pipeline.Kafka.Configuration;

/// <summary>
/// Validates <see cref="KafkaOptions"/> at startup and fails fast if required values are missing.
/// Registered via <c>AddKafkaInfrastructure</c> and triggered when the options are first resolved.
/// </summary>
public sealed class KafkaOptionsValidator : IValidateOptions<KafkaOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, KafkaOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BootstrapServers))
            return ValidateOptionsResult.Fail(
                "Kafka:BootstrapServers is required. Set environment variable KAFKA__BOOTSTRAPSERVERS");

        return ValidateOptionsResult.Success;
    }
}
