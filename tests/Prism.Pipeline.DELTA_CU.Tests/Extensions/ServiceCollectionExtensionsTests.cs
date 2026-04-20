using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.DELTA_CU.Extensions;

namespace Prism.Pipeline.DELTA_CU.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IFileStreamProvider,
            Prism.Pipeline.Core.IO.PhysicalFileStreamProvider>();
        services.AddDeltaCu(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Should_RegisterDeltaCuPipelineAsSingleton_When_AddDeltaCuCalled()
    {
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline first  = provider.GetRequiredService<ICanonicalPipeline>();
        ICanonicalPipeline second = provider.GetRequiredService<ICanonicalPipeline>();

        first.Should().BeSameAs(second);
    }

    [Fact]
    public void Should_RegisterICanonicalPipeline_When_AddDeltaCuCalled()
    {
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        pipeline.Should().NotBeNull();
        pipeline.CreditUnionId.Should().Be("DELTA_CU");
    }

    [Fact]
    public void Should_ResolveDeltaCuPipeline_When_RequestedByInterface()
    {
        ServiceProvider provider = BuildProvider();
        ICanonicalPipeline pipeline = provider.GetRequiredService<ICanonicalPipeline>();

        pipeline.Should().BeOfType<DeltaCuPipeline>();
    }
}
