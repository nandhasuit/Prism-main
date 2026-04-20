using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prism.Pipeline.Persistence.Migrations
{
    /// <inheritdoc />
    [Migration("20250323000000_AddContainerTelemetry")]
    public partial class AddContainerTelemetry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "container_telemetry");

            // ── container_telemetry.PodHealth ─────────────────────────────────
            // One row per prism service — upserted every 60 s from K8s API.
            migrationBuilder.CreateTable(
                name: "PodHealth",
                schema: "container_telemetry",
                columns: table => new
                {
                    Id              = table.Column<int>(nullable: false)
                                          .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceName     = table.Column<string>(maxLength: 200,  nullable: false),
                    PodName         = table.Column<string>(maxLength: 300,  nullable: false),
                    Namespace       = table.Column<string>(maxLength: 100,  nullable: false),
                    PodPhase        = table.Column<string>(maxLength: 50,   nullable: false),
                    ContainerState  = table.Column<string>(maxLength: 50,   nullable: true),
                    ContainerReason = table.Column<string>(maxLength: 200,  nullable: true),
                    IsReady         = table.Column<bool>(nullable: false),
                    RestartCount    = table.Column<int>(nullable: false),
                    NodeName        = table.Column<string>(maxLength: 200,  nullable: true),
                    PodIp           = table.Column<string>(maxLength: 50,   nullable: true),
                    PodStartTime    = table.Column<DateTimeOffset>(nullable: true),
                    CollectedAt     = table.Column<DateTimeOffset>(nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_ct_PodHealth", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "UQ_ct_PodHealth_ServiceName",
                schema: "container_telemetry",
                table: "PodHealth",
                column: "ServiceName",
                unique: true);

            // ── container_telemetry.NodeHealth ────────────────────────────────
            // One row per AKS node — upserted every 60 s.
            migrationBuilder.CreateTable(
                name: "NodeHealth",
                schema: "container_telemetry",
                columns: table => new
                {
                    Id                = table.Column<int>(nullable: false)
                                            .Annotation("SqlServer:Identity", "1, 1"),
                    NodeName          = table.Column<string>(maxLength: 200, nullable: false),
                    KubernetesVersion = table.Column<string>(maxLength: 100, nullable: true),
                    OsImage           = table.Column<string>(maxLength: 200, nullable: true),
                    NodeStatus        = table.Column<string>(maxLength: 50,  nullable: false),
                    IsReady           = table.Column<bool>(nullable: false),
                    CollectedAt       = table.Column<DateTimeOffset>(nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_ct_NodeHealth", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "UQ_ct_NodeHealth_NodeName",
                schema: "container_telemetry",
                table: "NodeHealth",
                column: "NodeName",
                unique: true);

            // ── container_telemetry.HealthSnapshots ───────────────────────────
            // Append-only time series for uptime/restart trend. Purged after 7 days.
            migrationBuilder.CreateTable(
                name: "HealthSnapshots",
                schema: "container_telemetry",
                columns: table => new
                {
                    Id           = table.Column<long>(nullable: false)
                                       .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceName  = table.Column<string>(maxLength: 200, nullable: false),
                    IsReady      = table.Column<bool>(nullable: false),
                    RestartCount = table.Column<int>(nullable: false),
                    PodPhase     = table.Column<string>(maxLength: 50,  nullable: false),
                    SnapshotTime = table.Column<DateTimeOffset>(nullable: false,
                                      defaultValueSql: "SYSUTCDATETIME()"),
                },
                constraints: table => table.PrimaryKey("PK_ct_HealthSnapshots", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "IX_ct_HealthSnapshots_ServiceName_SnapshotTime",
                schema: "container_telemetry",
                table: "HealthSnapshots",
                columns: new[] { "ServiceName", "SnapshotTime" });

            // ── container_telemetry.ClusterEvents ─────────────────────────────
            // Deduplicated K8s warning events. Purged after 7 days.
            migrationBuilder.CreateTable(
                name: "ClusterEvents",
                schema: "container_telemetry",
                columns: table => new
                {
                    Id          = table.Column<long>(nullable: false)
                                      .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceName = table.Column<string>(maxLength: 200, nullable: true),
                    ObjectKind  = table.Column<string>(maxLength: 50,  nullable: false),
                    ObjectName  = table.Column<string>(maxLength: 300, nullable: false),
                    Namespace   = table.Column<string>(maxLength: 100, nullable: false),
                    Reason      = table.Column<string>(maxLength: 100, nullable: false),
                    Message     = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EventCount  = table.Column<int>(nullable: false),
                    EventType   = table.Column<string>(maxLength: 20,  nullable: false),
                    FirstSeen   = table.Column<DateTimeOffset>(nullable: false),
                    LastSeen    = table.Column<DateTimeOffset>(nullable: false),
                    CollectedAt = table.Column<DateTimeOffset>(nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_ct_ClusterEvents", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "IX_ct_ClusterEvents_LastSeen",
                schema: "container_telemetry",
                table: "ClusterEvents",
                column: "LastSeen");

            migrationBuilder.CreateIndex(
                name: "IX_ct_ClusterEvents_ServiceName",
                schema: "container_telemetry",
                table: "ClusterEvents",
                column: "ServiceName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ClusterEvents",    schema: "container_telemetry");
            migrationBuilder.DropTable(name: "HealthSnapshots",  schema: "container_telemetry");
            migrationBuilder.DropTable(name: "NodeHealth",       schema: "container_telemetry");
            migrationBuilder.DropTable(name: "PodHealth",        schema: "container_telemetry");
        }
    }
}
