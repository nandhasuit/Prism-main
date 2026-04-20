using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.OmegaFcu.Configuration;

namespace Prism.Pipeline.OmegaFcu.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the OmegaFcu (Jack Henry Symitar SymXchange) canonical pipeline and its configuration.
    /// </summary>
    public static IServiceCollection AddOmegaFcu(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<OmegaFcuOptions>(options =>
            configuration.GetSection(OmegaFcuOptions.SectionName).Bind(options));

        services.AddSingleton<ICanonicalPipeline, OmegaFcuPipeline>();

        return services;
    }
}
