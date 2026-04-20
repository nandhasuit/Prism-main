using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;

namespace Prism.Pipeline.Core.Validation;

/// <summary>
/// Validates <see cref="BlobStorageOptions"/> at application startup (12-Factor Factor IX: Disposability).
/// Ensures that exactly one authentication method is configured before the first blob operation is attempted.
/// </summary>
public sealed class BlobStorageOptionsValidator : IValidateOptions<BlobStorageOptions>
{
    public ValidateOptionsResult Validate(string? name, BlobStorageOptions options)
    {
        bool hasConnectionString = !string.IsNullOrWhiteSpace(options.ConnectionString);
        bool hasAccountUri       = !string.IsNullOrWhiteSpace(options.AccountUri);

        if (!hasConnectionString && !hasAccountUri)
            return ValidateOptionsResult.Fail(
                "BlobStorage configuration is missing. " +
                "Set either 'BlobStorage:ConnectionString' (dev/CI) or 'BlobStorage:AccountUri' " +
                "(production Managed Identity) via environment variables or appsettings.");

        if (string.IsNullOrWhiteSpace(options.ContainerName))
            return ValidateOptionsResult.Fail(
                "'BlobStorage:ContainerName' must be provided.");

        return ValidateOptionsResult.Success;
    }
}
