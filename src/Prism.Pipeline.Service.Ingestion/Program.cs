using Prism.Pipeline.Observability;
using Prism.Pipeline.Observability.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Extensions;
using Prism.Pipeline.Core.Infrastructure;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Kafka.Services;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8081");

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddPipelineCore();
builder.Services.AddPipelinePersistence(builder.Configuration);
builder.Services.AddPipelineObservability(builder.Configuration);

builder.Services.Configure<BlobStorageOptions>(
    builder.Configuration.GetSection(BlobStorageOptions.SectionName));
builder.Services.AddSingleton<IBlobStorageService, AzureBlobStorageService>();

builder.Services.AddKafkaInfrastructure();

builder.Services
    .AddOptions<PipelineOptions>()
    .BindConfiguration(PipelineOptions.SectionName)
    .ValidateOnStart();

string[] activeCuIds = builder.Configuration
    .GetSection("Pipeline:ActiveCuIds")
    .GetChildren()
    .Select(s => s.Value ?? string.Empty)
    .Where(v => !string.IsNullOrEmpty(v))
    .ToArray();


foreach (string cuId in activeCuIds)
{
    string capturedCuId = cuId;

    builder.Services.Add(ServiceDescriptor.Singleton<IHostedService>(sp =>
    {
        IOptions<KafkaOptions> kafkaOpts = sp.GetRequiredService<IOptions<KafkaOptions>>();
        string groupId = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-ingestion";

        return new IngestionListener(
            consumer:            new KafkaConsumer<BlobDiscoveredEvent>(
                                     kafkaOpts, groupId,
                                     sp.GetRequiredService<ILogger<KafkaConsumer<BlobDiscoveredEvent>>>()),
            producer:            sp.GetRequiredService<IKafkaProducer<BlobDownloadCompletedEvent>>(),
            dlqProducer:         sp.GetRequiredService<IKafkaProducer<BlobDiscoveredEvent>>(),
            topicNaming:         sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:        kafkaOpts,
            logger:              sp.GetRequiredService<ILogger<IngestionListener>>(),
            blobService:         sp.GetRequiredService<IBlobStorageService>(),
            stageFailedProducer: sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:             sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:           sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                capturedCuId);
    }));
}

builder.Services.AddHostedService(sp =>
    new BlobPollerService(
        sp.GetRequiredService<IBlobStorageService>(),
        sp.GetRequiredService<IKafkaProducer<BlobDiscoveredEvent>>(),
        sp.GetRequiredService<ITopicNamingService>(),
        sp.GetRequiredService<IOptions<PipelineOptions>>(),
        sp.GetRequiredService<ILogger<BlobPollerService>>()));

WebApplication app = builder.Build();

IHostApplicationLifetime appLifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
appLifetime.ApplicationStarted.Register(() =>
{
    // Run DB init and topic provisioning after HTTP server is up so readiness probes succeed
    _ = Task.Run(async () =>
    {
        using IServiceScope scope = app.Services.CreateScope();
        PipelineDbContext db = scope.ServiceProvider.GetRequiredService<PipelineDbContext>();
        await db.Database.EnsureCreatedAsync().ConfigureAwait(false);

        if (activeCuIds.Length == 0) return;
        TopicProvisioningService provisioner = app.Services.GetRequiredService<TopicProvisioningService>();
        await provisioner.ProvisionAsync(activeCuIds, appLifetime.ApplicationStopping).ConfigureAwait(false);
    });
});

app.MapGet("/healthz", () => Results.Ok("healthy"));

await app.RunAsync().ConfigureAwait(false);
