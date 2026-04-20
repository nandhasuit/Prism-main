using Microsoft.EntityFrameworkCore;
using Prism.Pipeline.Persistence.Entities;

namespace Prism.Pipeline.Persistence;

public sealed class PipelineDbContext : DbContext
{
    public PipelineDbContext(DbContextOptions<PipelineDbContext> options) : base(options) { }

    public DbSet<PipelineRunLogEntity>          PipelineRunLogs       => Set<PipelineRunLogEntity>();
    public DbSet<MemberRecordEntity>           MemberRecords        => Set<MemberRecordEntity>();
    public DbSet<PipelineRunErrorEntity>        PipelineRunErrors     => Set<PipelineRunErrorEntity>();

    // ── Kafka metrics ─────────────────────────────────────────────────────────────
    public DbSet<KafkaTopicOffsetEntity>       KafkaTopicOffsets    => Set<KafkaTopicOffsetEntity>();
    public DbSet<KafkaConsumerGroupLagEntity>  KafkaConsumerLags    => Set<KafkaConsumerGroupLagEntity>();
    public DbSet<PipelineStageTimingEntity>    PipelineStageTimings => Set<PipelineStageTimingEntity>();
    public DbSet<DlqEventEntity>               DlqEvents            => Set<DlqEventEntity>();
    public DbSet<BatchJourneyEntity>           BatchJourneys        => Set<BatchJourneyEntity>();

    // ── Webhook monitoring ────────────────────────────────────────────────────
    public DbSet<WebhookEventEntity>           WebhookEvents        => Set<WebhookEventEntity>();

    // ── Container telemetry ───────────────────────────────────────────────────
    public DbSet<ContainerPodHealthEntity>       ContainerPodHealth       => Set<ContainerPodHealthEntity>();
    public DbSet<ContainerNodeHealthEntity>      ContainerNodeHealth      => Set<ContainerNodeHealthEntity>();
    public DbSet<ContainerHealthSnapshotEntity>  ContainerHealthSnapshots => Set<ContainerHealthSnapshotEntity>();
    public DbSet<ContainerClusterEventEntity>    ContainerClusterEvents   => Set<ContainerClusterEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ── PipelineRunLogs ────────────────────────────────────────────────
        modelBuilder.Entity<PipelineRunLogEntity>(e =>
        {
            e.ToTable("PipelineRunLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.CreditUnionId).HasMaxLength(100).IsRequired();
            e.Property(x => x.SourceFilePath).HasMaxLength(1000).IsRequired();
            e.Property(x => x.ProcessedAt).IsRequired();
            e.Property(x => x.CreatedAt).IsRequired()
             .HasDefaultValueSql("GETUTCDATE()");

            e.HasIndex(x => x.CreditUnionId);
            e.HasIndex(x => x.ProcessedAt);
        });

        // ── MemberRecords ─────────────────────────────────────────────────
        modelBuilder.Entity<MemberRecordEntity>(e =>
        {
            e.ToTable("MemberRecords");
            e.HasKey(x => x.Id);
            e.Property(x => x.MemberId).HasMaxLength(100).IsRequired();
            e.Property(x => x.CreditUnionId).HasMaxLength(100).IsRequired();
            e.Property(x => x.FirstName).HasMaxLength(200).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(200).IsRequired();
            e.Property(x => x.SsnLastFour).HasMaxLength(10);
            e.Property(x => x.Email).HasMaxLength(500);
            e.Property(x => x.Phone).HasMaxLength(50);
            e.Property(x => x.AddressLine1).HasMaxLength(500);
            e.Property(x => x.AddressLine2).HasMaxLength(500);
            e.Property(x => x.AddressCity).HasMaxLength(200);
            e.Property(x => x.AddressState).HasMaxLength(10);
            e.Property(x => x.AddressZipCode).HasMaxLength(20);
            e.Property(x => x.AddressCountry).HasMaxLength(100);
            e.Property(x => x.AccountNumber).HasMaxLength(100);
            e.Property(x => x.CreatedAt).IsRequired()
             .HasDefaultValueSql("GETUTCDATE()");

            e.HasIndex(x => new { x.CreditUnionId, x.MemberId });
            e.HasIndex(x => x.RunLogId);

            e.HasOne(x => x.RunLog)
             .WithMany(r => r.MemberRecords)
             .HasForeignKey(x => x.RunLogId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── PipelineRunErrors ──────────────────────────────────────────────
        modelBuilder.Entity<PipelineRunErrorEntity>(e =>
        {
            e.ToTable("PipelineRunErrors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(20).IsRequired();
            e.Property(x => x.FieldName).HasMaxLength(200);
            e.Property(x => x.RawValue).HasMaxLength(1000);

            e.HasOne(x => x.RunLog)
             .WithMany(r => r.Errors)
             .HasForeignKey(x => x.RunLogId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── kafka.TopicOffsets ─────────────────────────────────────────────
        modelBuilder.Entity<KafkaTopicOffsetEntity>(e =>
        {
            e.ToTable("TopicOffsets", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.TopicName).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.CollectedAt);
            e.HasIndex(x => new { x.TopicName, x.PartitionId });
        });

        // ── kafka.ConsumerGroupLags ────────────────────────────────────────
        modelBuilder.Entity<KafkaConsumerGroupLagEntity>(e =>
        {
            e.ToTable("ConsumerGroupLags", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.GroupId).HasMaxLength(300).IsRequired();
            e.Property(x => x.GroupState).HasMaxLength(50).IsRequired();
            e.Property(x => x.TopicName).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.CollectedAt);
            e.HasIndex(x => new { x.GroupId, x.TopicName });
        });

        // ── kafka.PipelineStageTimings ─────────────────────────────────────
        modelBuilder.Entity<PipelineStageTimingEntity>(e =>
        {
            e.ToTable("PipelineStageTimings", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.CuId).HasMaxLength(100).IsRequired();
            e.Property(x => x.StageName).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.CorrelationId);
            e.HasIndex(x => new { x.CuId, x.StageName });
        });

        // ── kafka.DlqEvents ────────────────────────────────────────────────
        modelBuilder.Entity<DlqEventEntity>(e =>
        {
            e.ToTable("DlqEvents", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.TopicName).HasMaxLength(300).IsRequired();
            e.Property(x => x.StageName).HasMaxLength(100).IsRequired();
            e.Property(x => x.CuId).HasMaxLength(100).IsRequired();
            e.Property(x => x.Payload).HasColumnType("nvarchar(max)");
            e.Property(x => x.RecurrenceCount).HasDefaultValue(1);
            e.HasIndex(x => x.CorrelationId);
            e.HasIndex(x => x.OccurredAt);
            // Prevents duplicate rows when DlqMonitorService replays Kafka history.
            // Filtered to exclude Guid.Empty (unparseable payloads) so those are
            // still allowed to accumulate as distinct rows.
            e.HasIndex(x => new { x.CorrelationId, x.StageName })
             .IsUnique()
             .HasFilter("[CorrelationId] != '00000000-0000-0000-0000-000000000000'")
             .HasDatabaseName("UQ_DlqEvents_CorrelationId_StageName");
        });

        // ── kafka.BatchJourneys ────────────────────────────────────────────
        modelBuilder.Entity<BatchJourneyEntity>(e =>
        {
            e.ToTable("BatchJourneys", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.CuId).HasMaxLength(100).IsRequired();
            e.Property(x => x.BlobName).HasMaxLength(1000).IsRequired();
            e.Property(x => x.FinalStatus).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.CorrelationId).IsUnique();
            e.HasIndex(x => x.BatchId);
            e.HasIndex(x => x.IngestedAt);
        });

        // ── kafka.WebhookEvents ────────────────────────────────────────────
        modelBuilder.Entity<WebhookEventEntity>(e =>
        {
            e.ToTable("WebhookEvents", schema: "kafka");
            e.HasKey(x => x.Id);
            e.Property(x => x.EventType).HasMaxLength(100).IsRequired();
            e.Property(x => x.Status).HasMaxLength(50).IsRequired();
            e.Property(x => x.CuId).HasMaxLength(100);
            e.Property(x => x.BlobName).HasMaxLength(1000);
            e.Property(x => x.ErrorMessage).HasMaxLength(2000);
            e.Property(x => x.ReceivedAt).IsRequired()
             .HasDefaultValueSql("GETUTCDATE()");

            e.HasIndex(x => x.ReceivedAt);
            e.HasIndex(x => x.Status);
        });

        // ── container_telemetry.PodHealth ──────────────────────────────────────
        modelBuilder.Entity<ContainerPodHealthEntity>(e =>
        {
            e.ToTable("PodHealth", schema: "container_telemetry");
            e.HasKey(x => x.Id);
            e.Property(x => x.ServiceName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PodName).HasMaxLength(300).IsRequired();
            e.Property(x => x.Namespace).HasMaxLength(100).IsRequired();
            e.Property(x => x.PodPhase).HasMaxLength(50).IsRequired();
            e.Property(x => x.ContainerState).HasMaxLength(50);
            e.Property(x => x.ContainerReason).HasMaxLength(200);
            e.Property(x => x.NodeName).HasMaxLength(200);
            e.Property(x => x.PodIp).HasMaxLength(50);
            e.HasIndex(x => x.ServiceName).IsUnique().HasDatabaseName("UQ_ct_PodHealth_ServiceName");
        });

        // ── container_telemetry.NodeHealth ─────────────────────────────────────
        modelBuilder.Entity<ContainerNodeHealthEntity>(e =>
        {
            e.ToTable("NodeHealth", schema: "container_telemetry");
            e.HasKey(x => x.Id);
            e.Property(x => x.NodeName).HasMaxLength(200).IsRequired();
            e.Property(x => x.KubernetesVersion).HasMaxLength(100);
            e.Property(x => x.OsImage).HasMaxLength(200);
            e.Property(x => x.NodeStatus).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.NodeName).IsUnique().HasDatabaseName("UQ_ct_NodeHealth_NodeName");
        });

        // ── container_telemetry.HealthSnapshots ────────────────────────────────
        modelBuilder.Entity<ContainerHealthSnapshotEntity>(e =>
        {
            e.ToTable("HealthSnapshots", schema: "container_telemetry");
            e.HasKey(x => x.Id);
            e.Property(x => x.ServiceName).HasMaxLength(200).IsRequired();
            e.Property(x => x.PodPhase).HasMaxLength(50).IsRequired();
            e.Property(x => x.SnapshotTime).HasDefaultValueSql("SYSUTCDATETIME()");
            e.HasIndex(x => new { x.ServiceName, x.SnapshotTime })
             .HasDatabaseName("IX_ct_HealthSnapshots_ServiceName_SnapshotTime");
        });

        // ── container_telemetry.ClusterEvents ──────────────────────────────────
        modelBuilder.Entity<ContainerClusterEventEntity>(e =>
        {
            e.ToTable("ClusterEvents", schema: "container_telemetry");
            e.HasKey(x => x.Id);
            e.Property(x => x.ServiceName).HasMaxLength(200);
            e.Property(x => x.ObjectKind).HasMaxLength(50).IsRequired();
            e.Property(x => x.ObjectName).HasMaxLength(300).IsRequired();
            e.Property(x => x.Namespace).HasMaxLength(100).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(100).IsRequired();
            e.Property(x => x.Message).HasColumnType("nvarchar(max)");
            e.Property(x => x.EventType).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.LastSeen).HasDatabaseName("IX_ct_ClusterEvents_LastSeen");
            e.HasIndex(x => x.ServiceName).HasDatabaseName("IX_ct_ClusterEvents_ServiceName");
        });
    }
}
