using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Persistence.Tests.Extensions;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddPipelinePersistence_MissingConnectionString_ThrowsInvalidOperationException()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        IServiceCollection services = new ServiceCollection();

        // Act
        Action act = () => services.AddPipelinePersistence(config);

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*PipelineDb*");
    }

    [Fact]
    public void AddPipelinePersistence_WithConnectionString_RegistersPipelineResultRepository()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PipelineDb"] = "Server=localhost;Database=test;Integrated Security=true"
            })
            .Build();
        IServiceCollection services = new ServiceCollection();

        // Act
        services.AddPipelinePersistence(config);

        // Assert
        ServiceDescriptor? descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IPipelineResultRepository));
        descriptor.Should().NotBeNull();
        descriptor!.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void AddPipelinePersistence_WithConnectionString_RegistersCanonicalRepository()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PipelineDb"] = "Server=localhost;Database=test;Integrated Security=true"
            })
            .Build();
        IServiceCollection services = new ServiceCollection();

        // Act
        services.AddPipelinePersistence(config);

        // Assert
        ServiceDescriptor? descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ICanonicalRepository));
        descriptor.Should().NotBeNull();
        descriptor!.Lifetime.Should().Be(ServiceLifetime.Scoped);
    }

    [Fact]
    public void AddPipelinePersistence_WithConnectionString_RegistersKafkaMetricsRepositoryAsSingleton()
    {
        // Arrange
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PipelineDb"] = "Server=localhost;Database=test;Integrated Security=true"
            })
            .Build();
        IServiceCollection services = new ServiceCollection();

        // Act
        services.AddPipelinePersistence(config);

        // Assert
        ServiceDescriptor? descriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IKafkaMetricsRepository));
        descriptor.Should().NotBeNull();
        descriptor!.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }
}
