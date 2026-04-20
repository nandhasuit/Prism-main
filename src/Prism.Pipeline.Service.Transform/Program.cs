using Prism.Pipeline.Observability;
using Prism.Pipeline.Observability.Extensions;
using Microsoft.Extensions.Options;
using Prism.Pipeline.Core.Configuration;
using Prism.Pipeline.Core.Contracts;
using Prism.Pipeline.Core.Extensions;
using Prism.Pipeline.Core.Infrastructure;
using Prism.Pipeline.AlphaCccu.Extensions;
using Prism.Pipeline.CreditUnionJson.Extensions;
using Prism.Pipeline.SIGMA_CCCU.Extensions;
using Prism.Pipeline.DELTA_CU.Extensions;
using Prism.Pipeline.OmegaFcu.Extensions;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Kafka.Services;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Events;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8082");

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddPipelineCore();
builder.Services.AddCreditUnionJson(builder.Configuration);
builder.Services.AddAlphaCccu(builder.Configuration);
builder.Services.AddSigmaCccu(builder.Configuration);
builder.Services.AddDeltaCu(builder.Configuration);
builder.Services.AddOmegaFcu(builder.Configuration);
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
        string groupId = $"{kafkaOpts.Value.ConsumerGroupPrefix}-{capturedCuId}-transform";

        return new TransformListener(
            consumer:             new KafkaConsumer<BlobDownloadCompletedEvent>(
                                      kafkaOpts, groupId,
                                      sp.GetRequiredService<ILogger<KafkaConsumer<BlobDownloadCompletedEvent>>>()),
            producer:             sp.GetRequiredService<IKafkaProducer<TransformCompletedEvent>>(),
            dlqProducer:          sp.GetRequiredService<IKafkaProducer<BlobDownloadCompletedEvent>>(),
            topicNaming:          sp.GetRequiredService<ITopicNamingService>(),
            kafkaOptions:         kafkaOpts,
            logger:               sp.GetRequiredService<ILogger<TransformListener>>(),
            pipelines:             sp.GetServices<ICanonicalPipeline>(),
            blobService:          sp.GetRequiredService<IBlobStorageService>(),
            pipelineOptions:      sp.GetRequiredService<IOptions<PipelineOptions>>(),
            memberFailedProducer: sp.GetRequiredService<IKafkaProducer<MemberTransformFailedEvent>>(),
            batchAbortedProducer: sp.GetRequiredService<IKafkaProducer<BatchAbortedEvent>>(),
            stageFailedProducer:  sp.GetRequiredService<IKafkaProducer<StageFailedEvent>>(),
            metrics:              sp.GetRequiredService<IKafkaMetricsRepository>(),
            telemetry:            sp.GetRequiredService<IPipelineTelemetryService>(),
            cuId:                 capturedCuId);
    }));
}

WebApplication app = builder.Build();

IHostApplicationLifetime appLifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
appLifetime.ApplicationStarted.Register(() =>
{
    if (activeCuIds.Length == 0) return;
    TopicProvisioningService provisioner = app.Services.GetRequiredService<TopicProvisioningService>();
    _ = provisioner.ProvisionAsync(activeCuIds, appLifetime.ApplicationStopping);
});

app.MapGet("/healthz", () => Results.Ok("healthy"));

await app.RunAsync().ConfigureAwait(false);
