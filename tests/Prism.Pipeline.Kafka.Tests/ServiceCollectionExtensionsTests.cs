using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Services;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka.Tests;

public sealed class ServiceCollectionExtensionsTests
{
    private static ServiceProvider BuildProvider()
    {
        IServiceCollection services = new ServiceCollection();
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Kafka:BootstrapServers"] = "localhost:9092"
            })
            .Build();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddKafkaInfrastructure();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddKafkaInfrastructure_RegistersTopicNamingServiceAsSingleton()
    {
        // Arrange
        ServiceProvider provider = BuildProvider();

        // Act
        ITopicNamingService first = provider.GetRequiredService<ITopicNamingService>();
        ITopicNamingService second = provider.GetRequiredService<ITopicNamingService>();

        // Assert
        first.Should().BeOfType<TopicNamingService>();
        first.Should().BeSameAs(second);
    }

    [Fact]
    public void AddKafkaInfrastructure_RegistersTopicProvisioningService()
    {
        // Arrange
        ServiceProvider provider = BuildProvider();

        // Act
        TopicProvisioningService service = provider.GetRequiredService<TopicProvisioningService>();

        // Assert
        service.Should().NotBeNull();
    }

    [Fact]
    public void AddKafkaInfrastructure_RegistersKafkaOptionsValidator()
    {
        // Arrange
        ServiceProvider provider = BuildProvider();

        // Act
        IValidateOptions<KafkaOptions> validator = provider.GetRequiredService<IValidateOptions<KafkaOptions>>();

        // Assert
        validator.Should().BeOfType<KafkaOptionsValidator>();
    }
}
