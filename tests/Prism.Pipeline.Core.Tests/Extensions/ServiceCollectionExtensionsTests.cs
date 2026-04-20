using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Extensions;
using Prism.Pipeline.Core.IO;
using Prism.Pipeline.Core.Readers;
using Prism.Pipeline.Core.Validation;

namespace Prism.Pipeline.Core.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddPipelineCore();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddPipelineCore_RegistersCsvFileReaderAsIFileReader()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IEnumerable<IFileReader> readers = provider.GetServices<IFileReader>();

        // Assert
        readers.Should().Contain(r => r is CsvFileReader);
    }

    [Fact]
    public void AddPipelineCore_RegistersJsonFileReaderAsIFileReader()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IEnumerable<IFileReader> readers = provider.GetServices<IFileReader>();

        // Assert
        readers.Should().Contain(r => r is JsonFileReader);
    }

    [Fact]
    public void AddPipelineCore_RegistersXmlFileReaderAsIFileReader()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IEnumerable<IFileReader> readers = provider.GetServices<IFileReader>();

        // Assert
        readers.Should().Contain(r => r is XmlFileReader);
    }

    [Fact]
    public void AddPipelineCore_RegistersExcelFileReaderAsIFileReader()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IEnumerable<IFileReader> readers = provider.GetServices<IFileReader>();

        // Assert
        readers.Should().Contain(r => r is ExcelFileReader);
    }

    [Fact]
    public void AddPipelineCore_RegistersFileReaderFactory()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        FileReaderFactory factory = provider.GetRequiredService<FileReaderFactory>();

        // Assert
        factory.Should().NotBeNull();
    }

    [Fact]
    public void AddPipelineCore_RegistersPhysicalFileStreamProvider()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IFileStreamProvider streamProvider = provider.GetRequiredService<IFileStreamProvider>();

        // Assert
        streamProvider.Should().BeOfType<PhysicalFileStreamProvider>();
    }

    [Fact]
    public void AddPipelineCore_RegistersBlobStorageOptionsValidator()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        IValidateOptions<BlobStorageOptions> validator =
            provider.GetRequiredService<IValidateOptions<BlobStorageOptions>>();

        // Assert
        validator.Should().BeOfType<BlobStorageOptionsValidator>();
    }
}
