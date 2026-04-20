using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.AlphaCccu.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.SIGMA_CCCU.Configuration;

namespace Prism.Pipeline.SIGMA_CCCU.Extensions;

/// <summary>
/// DI registration extension for the Sigma CCCU (DNA Fiserv) pipeline.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSigmaCccu(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Own options
        services.Configure<SigmaCccuOptions>(options =>
            configuration.GetSection(SigmaCccuOptions.SectionName).Bind(options));

        // AlphaCccu options — required by SigmaCccuPipeline constructor to instantiate AlphaCccuPipeline.
        // Do NOT call AddAlphaCccu() here — that would register AlphaCccuPipeline as ICanonicalPipeline
        // and break per-CU pipeline resolution. Configure options only.
        services.Configure<AlphaCccuOptions>(options =>
            configuration.GetSection(AlphaCccuOptions.SectionName).Bind(options));

        // Register only this pipeline as ICanonicalPipeline
        services.AddSingleton<ICanonicalPipeline, SigmaCccuPipeline>();

        return services;
    }
}
