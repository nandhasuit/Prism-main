using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.IO;
using Prism.Pipeline.OmegaFcu.Extensions;

namespace Prism.Pipeline.OmegaFcu.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFileStreamProvider, PhysicalFileStreamProvider>();
        services.AddOmegaFcu(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Should_RegisterICanonicalPipeline_AsOmegaFcuPipeline()
    {
        // Arrange & Act
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        // Assert
        pipeline.Should().BeOfType<OmegaFcuPipeline>();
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

    [Fact]
    public void Should_RegisteredPipeline_HaveCorrectCreditUnionId()
    {
        ServiceProvider   provider = BuildProvider();
        ICanonicalPipeline pipeline  = provider.GetRequiredService<ICanonicalPipeline>();

        pipeline.CreditUnionId.Should().Be("OMEGA_FCU");
    }
}
