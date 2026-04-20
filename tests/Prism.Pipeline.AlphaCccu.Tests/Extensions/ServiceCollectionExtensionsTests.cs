using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.AlphaCccu.Extensions;
using Prism.Pipeline.Core.Contracts;

namespace Prism.Pipeline.AlphaCccu.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddAlphaCccu(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Should_RegisterICanonicalPipeline_AsAlphaCccuPipeline()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        pipeline.Should().BeOfType<AlphaCccuPipeline>();
    }

    [Fact]
    public void Should_RegisterICanonicalPipeline_AsSingleton()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline first  = provider.GetRequiredService<ICanonicalPipeline>();
        ICanonicalPipeline second = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        first.Should().BeSameAs(second);
    }
}
