using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.CreditUnionJson;
using Prism.Pipeline.CreditUnionJson.Extensions;

namespace Prism.Pipeline.CreditUnionJson.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<Prism.Pipeline.Core.Contracts.IFileStreamProvider,
            Prism.Pipeline.Core.IO.PhysicalFileStreamProvider>();
        services.AddCreditUnionJson(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddCreditUnionJson_RegistersCreditUnionJsonPipelineAsICanonicalPipeline()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        pipeline.Should().BeOfType<CreditUnionJsonPipeline>();
    }

    [Fact]
    public void AddCreditUnionJson_RegistersICanonicalPipelineAsSingleton()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline first = provider.GetRequiredService<ICanonicalPipeline>();
        ICanonicalPipeline second = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        first.Should().BeSameAs(second);
    }
}
