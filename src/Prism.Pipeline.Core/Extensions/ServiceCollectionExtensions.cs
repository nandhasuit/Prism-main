using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.IO;
using Prism.Pipeline.Core.Readers;
using Prism.Pipeline.Core.Validation;

namespace Prism.Pipeline.Core.Extensions;

/// <summary>
/// DI registration helpers for the Core library.
/// Call <see cref="AddPipelineCore"/> in any host (Runner, Lambda, Worker Service, etc.).
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Core infrastructure:
    ///   - All built-in file readers (CSV, JSON, XML, Excel)
    ///   - <see cref="FileReaderFactory"/>
    ///   - <see cref="IFileStreamProvider"/> (physical file system; swap in tests)
    ///   - Startup validator for <see cref="BlobStorageOptions"/>
    /// Individual credit union pipelines are registered separately via
    /// their own <c>AddCreditUnion*</c> extension methods.
    /// </summary>
    public static IServiceCollection AddPipelineCore(this IServiceCollection services)
    {
        // Register all built-in readers as IFileReader
        services.AddSingleton<IFileReader, CsvFileReader>();
        services.AddSingleton<IFileReader, JsonFileReader>();
        services.AddSingleton<IFileReader, XmlFileReader>();
        services.AddSingleton<IFileReader, ExcelFileReader>();

        // Factory resolves the correct reader by file extension
        services.AddSingleton<FileReaderFactory>();

        // DIP: pipelines depend on this abstraction, not File.OpenRead directly
        services.AddSingleton<IFileStreamProvider, PhysicalFileStreamProvider>();

        // 12-Factor III / IX: validate blob config at startup, not at first use
        services.AddSingleton<IValidateOptions<BlobStorageOptions>, BlobStorageOptionsValidator>();

        return services;
    }
}
