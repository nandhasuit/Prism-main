using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Kafka.Services;
using Prism.Pipeline.Messaging.Interfaces;

namespace Prism.Pipeline.Kafka;

/// <summary>
/// Dependency injection registration for the Kafka infrastructure layer.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers Kafka configuration, topic naming, topic provisioning, and the open-generic
    /// producer into the DI container.
    /// Call this once from your application's composition root.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddKafkaInfrastructure(this IServiceCollection services)
    {
        // Options — validated eagerly at startup via KafkaOptionsValidator
        services
            .AddOptions<KafkaOptions>()
            .BindConfiguration(KafkaOptions.SectionName)
            .ValidateOnStart();

        services.AddSingleton<IValidateOptions<KafkaOptions>, KafkaOptionsValidator>();

        // Topic naming (pure, stateless — singleton is safe)
        services.AddSingleton<ITopicNamingService, TopicNamingService>();

        // Topic provisioning (holds no long-lived connections — singleton is fine)
        services.AddSingleton<TopicProvisioningService>();

        // Open-generic producer — each consumer of IKafkaProducer<T> gets its own instance
        services.AddTransient(typeof(IKafkaProducer<>), typeof(KafkaProducer<>));

        return services;
    }
}
