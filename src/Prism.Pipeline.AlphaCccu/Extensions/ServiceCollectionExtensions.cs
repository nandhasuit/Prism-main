using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.Core.Contracts;

namespace Prism.Pipeline.AlphaCccu.Extensions;

/// <summary>
/// DI registration extension for the Alpha CCCU (DNA Fiserv) pipeline.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAlphaCccu(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AlphaCccuOptions>(options =>
            configuration.GetSection(AlphaCccuOptions.SectionName).Bind(options));

        services.AddSingleton<ICanonicalPipeline, AlphaCccuPipeline>();

        return services;
    }
}
