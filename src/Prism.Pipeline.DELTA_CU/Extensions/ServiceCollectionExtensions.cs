using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.DELTA_CU.Configuration;

namespace Prism.Pipeline.DELTA_CU.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DELTA_CU (Jack Henry Symitar SymXchange) canonical pipeline and its configuration.
    /// </summary>
    public static IServiceCollection AddDeltaCu(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<DeltaCuOptions>(options =>
            configuration.GetSection(DeltaCuOptions.SectionName).Bind(options));

        services.AddSingleton<ICanonicalPipeline, DeltaCuPipeline>();

        return services;
    }
}
