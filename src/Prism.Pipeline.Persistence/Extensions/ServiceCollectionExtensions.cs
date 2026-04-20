using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prism.Pipeline.Persistence.Repositories;

namespace Prism.Pipeline.Persistence.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers both DbContexts (legacy + canonical) and their repositories.
    /// Reads the connection string from configuration key "ConnectionStrings:PipelineDb".
    /// </summary>
    public static IServiceCollection AddPipelinePersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("PipelineDb")
            ?? throw new InvalidOperationException(
                "Connection string 'PipelineDb' is not configured. " +
                "Add it to appsettings.json under 'ConnectionStrings:PipelineDb'.");

        // Legacy flat-record context (PipelineRunLogs / MemberRecords / PipelineRunErrors)
        services.AddDbContext<PipelineDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions =>
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null)));

        // Canonical schema context (cfl.CU_* / audit.IngestionBatches) — no migrations
        // CommandTimeout raised to 300s: bulk SaveChangesAsync for large CU files
        // (5k members, 9k accounts, 31k transactions) can exceed the default 30s.
        services.AddDbContext<CanonicalDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null);
                sqlOptions.CommandTimeout(300);
            }));

        services.AddScoped<IPipelineResultRepository, PipelineResultRepository>();
        services.AddScoped<ICanonicalRepository, CanonicalRepository>();
        services.AddScoped<IPipelineValidationRepository, PipelineValidationRepository>();
        services.AddScoped<IWebhookMonitorRepository, WebhookMonitorRepository>();

        // IDbContextFactory allows singleton services (BackgroundService listeners,
        // KafkaMetricsCollectorService, DlqMonitorService) to create short-lived
        // DbContext instances per operation without DI lifetime conflicts.
        services.AddDbContextFactory<PipelineDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions =>
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 5,
                    maxRetryDelay: TimeSpan.FromSeconds(30),
                    errorNumbersToAdd: null)),
            ServiceLifetime.Singleton);

        services.AddSingleton<IKafkaMetricsRepository, KafkaMetricsRepository>();
        services.AddSingleton<IContainerTelemetryRepository, ContainerTelemetryRepository>();

        return services;
    }
}
