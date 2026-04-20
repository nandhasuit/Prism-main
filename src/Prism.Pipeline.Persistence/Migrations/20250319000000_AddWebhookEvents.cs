using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prism.Pipeline.Persistence.Migrations
{
    /// <inheritdoc />
    [Migration("20250319000000_AddWebhookEvents")]
    public partial class AddWebhookEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "kafka");

            migrationBuilder.CreateTable(
                name: "WebhookEvents",
                schema: "kafka",
                columns: table => new
                {
                    Id                   = table.Column<int>(nullable: false)
                                               .Annotation("SqlServer:Identity", "1, 1"),
                    ReceivedAt           = table.Column<DateTimeOffset>(nullable: false,
                                               defaultValueSql: "GETUTCDATE()"),
                    EventType            = table.Column<string>(maxLength: 100, nullable: false),
                    Status               = table.Column<string>(maxLength: 50, nullable: false),
                    CuId                 = table.Column<string>(maxLength: 100, nullable: true),
                    BlobName             = table.Column<string>(maxLength: 1000, nullable: true),
                    CorrelationId        = table.Column<Guid>(nullable: true),
                    ErrorMessage         = table.Column<string>(maxLength: 2000, nullable: true),
                    ProcessingDurationMs = table.Column<long>(nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_kafka_WebhookEvents", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "IX_kafka_WebhookEvents_ReceivedAt",
                schema: "kafka",
                table: "WebhookEvents",
                column: "ReceivedAt");

            migrationBuilder.CreateIndex(
                name: "IX_kafka_WebhookEvents_Status",
                schema: "kafka",
                table: "WebhookEvents",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "WebhookEvents", schema: "kafka");
        }
    }
}
