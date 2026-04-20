using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.SIGMA_CCCU.Extensions;

namespace Prism.Pipeline.SIGMA_CCCU.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    /// <summary>
    /// Builds a DI provider with the minimum registrations needed to resolve
    /// <see cref="SigmaCccuPipeline"/> — logging (for both Sigma and inner Alpha loggers)
    /// plus the extension method under test.
    /// </summary>
    private static ServiceProvider BuildProvider()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSigmaCccu(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Should_RegisterICanonicalPipeline_AsSigmaCccuPipeline()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        pipeline.Should().BeOfType<SigmaCccuPipeline>();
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
