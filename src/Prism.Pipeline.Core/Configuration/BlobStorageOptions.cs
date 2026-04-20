namespace Prism.Pipeline.Core.Configuration;

/// <summary>
/// Bound from the <c>BlobStorage</c> section in appsettings.json.
/// </summary>
public sealed class BlobStorageOptions
{
    public static readonly string SectionName = "BlobStorage";

    /// <summary>
    /// Azure Storage connection string.
    /// For local development use the Azurite emulator connection string or
    /// "UseDevelopmentStorage=true".
    /// For production, prefer Managed Identity and leave this empty —
    /// set <see cref="AccountUri"/> instead.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Storage account URI (e.g. "https://&lt;account&gt;.blob.core.windows.net").
    /// Used when authenticating via Managed Identity instead of a connection string.
    /// </summary>
    public string? AccountUri { get; set; }

    /// <summary>Name of the blob container that holds CU data files.</summary>
    public required string ContainerName { get; set; }

}
