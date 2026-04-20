using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.CreditUnionJson.Configuration;

namespace Prism.Pipeline.CreditUnionJson.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the CreditUnionJson (Keystone) canonical pipeline and its configuration.
    /// </summary>
    public static IServiceCollection AddCreditUnionJson(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<CreditUnionJsonOptions>(options =>
            configuration.GetSection(CreditUnionJsonOptions.SectionName).Bind(options));

        services.AddSingleton<ICanonicalPipeline, CreditUnionJsonPipeline>();

        return services;
    }
}
