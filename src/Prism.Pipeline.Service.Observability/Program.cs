using Microsoft.Extensions.Options;
using Prism.Pipeline.Kafka;
using Prism.Pipeline.Kafka.Configuration;
using Prism.Pipeline.Kafka.Infrastructure;
using Prism.Pipeline.Listeners;
using Prism.Pipeline.Listeners.Configuration;
using Prism.Pipeline.Messaging.Interfaces;
using Prism.Pipeline.Persistence.Extensions;
using Prism.Pipeline.Persistence.Repositories;
using Prism.Pipeline.Service.Observability;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://0.0.0.0:8086");

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddPipelinePersistence(builder.Configuration);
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

builder.Services.AddHostedService(sp =>
{
    ITopicNamingService naming = sp.GetRequiredService<ITopicNamingService>();
    List<string> allTopics = activeCuIds.SelectMany(id => new[]
    {
        naming.IngestionTopic(id),        naming.TransformTopic(id),
        naming.SchemaValidationTopic(id), naming.RulesValidationTopic(id),
        naming.PublishingTopic(id),
        naming.IngestionDlq(id),          naming.TransformDlq(id),
        naming.SchemaValidationDlq(id),   naming.RulesValidationDlq(id),
        naming.PublishingDlq(id),
    }).ToList();

    return new KafkaMetricsCollectorService(
        sp.GetRequiredService<IOptions<KafkaOptions>>(),
        allTopics,
        sp.GetRequiredService<IKafkaMetricsRepository>(),
        sp.GetRequiredService<ILogger<KafkaMetricsCollectorService>>());
});

builder.Services.AddHostedService(sp =>
{
    ITopicNamingService naming = sp.GetRequiredService<ITopicNamingService>();
    List<string> dlqTopics = activeCuIds.SelectMany(id => new[]
    {
        naming.IngestionDlq(id),        naming.TransformDlq(id),
        naming.SchemaValidationDlq(id), naming.RulesValidationDlq(id),
        naming.PublishingDlq(id),
    }).ToList();

    return new DlqMonitorService(
        sp.GetRequiredService<IOptions<KafkaOptions>>(),
        dlqTopics,
        sp.GetRequiredService<IKafkaMetricsRepository>(),
        sp.GetRequiredService<ILogger<DlqMonitorService>>());
});

builder.Services.AddHostedService(sp =>
    new ContainerTelemetryCollectorService(
        sp.GetRequiredService<IContainerTelemetryRepository>(),
        sp.GetRequiredService<ILogger<ContainerTelemetryCollectorService>>()));

WebApplication app = builder.Build();
app.MapGet("/healthz", () => Results.Ok("healthy"));
await app.RunAsync().ConfigureAwait(false);
