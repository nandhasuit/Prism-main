using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prism.Pipeline.Persistence.Migrations
{
    /// <inheritdoc />
    [Migration("20250227000000_InitialSchema")]
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PipelineRunLogs",
                columns: table => new
                {
                    Id            = table.Column<int>(nullable: false)
                                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreditUnionId  = table.Column<string>(maxLength: 100, nullable: false),
                    SourceFilePath = table.Column<string>(maxLength: 1000, nullable: false),
                    ProcessedAt    = table.Column<DateTimeOffset>(nullable: false),
                    TotalRows      = table.Column<int>(nullable: false),
                    SuccessCount   = table.Column<int>(nullable: false),
                    ErrorCount     = table.Column<int>(nullable: false),
                    IsSuccess      = table.Column<bool>(nullable: false),
                    CreatedAt      = table.Column<DateTimeOffset>(nullable: false,
                                        defaultValueSql: "GETUTCDATE()")
                },
                constraints: table => table.PrimaryKey("PK_PipelineRunLogs", x => x.Id));

            migrationBuilder.CreateIndex(
                name: "IX_PipelineRunLogs_CreditUnionId",
                table: "PipelineRunLogs",
                column: "CreditUnionId");

            migrationBuilder.CreateIndex(
                name: "IX_PipelineRunLogs_ProcessedAt",
                table: "PipelineRunLogs",
                column: "ProcessedAt");

            migrationBuilder.CreateTable(
                name: "MemberRecords",
                columns: table => new
                {
                    Id               = table.Column<int>(nullable: false)
                                           .Annotation("SqlServer:Identity", "1, 1"),
                    RunLogId         = table.Column<int>(nullable: false),
                    MemberId         = table.Column<string>(maxLength: 100, nullable: false),
                    CreditUnionId    = table.Column<string>(maxLength: 100, nullable: false),
                    FirstName        = table.Column<string>(maxLength: 200, nullable: false),
                    LastName         = table.Column<string>(maxLength: 200, nullable: false),
                    DateOfBirth      = table.Column<DateOnly>(nullable: true),
                    SsnLastFour      = table.Column<string>(maxLength: 10, nullable: true),
                    Email            = table.Column<string>(maxLength: 500, nullable: true),
                    Phone            = table.Column<string>(maxLength: 50, nullable: true),
                    AddressLine1     = table.Column<string>(maxLength: 500, nullable: true),
                    AddressLine2     = table.Column<string>(maxLength: 500, nullable: true),
                    AddressCity      = table.Column<string>(maxLength: 200, nullable: true),
                    AddressState     = table.Column<string>(maxLength: 10, nullable: true),
                    AddressZipCode   = table.Column<string>(maxLength: 20, nullable: true),
                    AddressCountry   = table.Column<string>(maxLength: 100, nullable: true),
                    AccountNumber    = table.Column<string>(maxLength: 100, nullable: true),
                    LoanBalanceCents = table.Column<long>(nullable: true),
                    EnrollmentDate   = table.Column<DateOnly>(nullable: true),
                    ProcessedAt      = table.Column<DateTimeOffset>(nullable: false),
                    CreatedAt        = table.Column<DateTimeOffset>(nullable: false,
                                           defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberRecords_PipelineRunLogs_RunLogId",
                        column: x => x.RunLogId,
                        principalTable: "PipelineRunLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberRecords_CreditUnionId_MemberId",
                table: "MemberRecords",
                columns: new[] { "CreditUnionId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_MemberRecords_RunLogId",
                table: "MemberRecords",
                column: "RunLogId");

            migrationBuilder.CreateTable(
                name: "PipelineRunErrors",
                columns: table => new
                {
                    Id        = table.Column<int>(nullable: false)
                                    .Annotation("SqlServer:Identity", "1, 1"),
                    RunLogId  = table.Column<int>(nullable: false),
                    RowIndex  = table.Column<int>(nullable: false),
                    FieldName = table.Column<string>(maxLength: 200, nullable: true),
                    Message   = table.Column<string>(maxLength: 2000, nullable: false),
                    Severity  = table.Column<string>(maxLength: 20, nullable: false),
                    RawValue  = table.Column<string>(maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PipelineRunErrors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PipelineRunErrors_PipelineRunLogs_RunLogId",
                        column: x => x.RunLogId,
                        principalTable: "PipelineRunLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PipelineRunErrors");
            migrationBuilder.DropTable(name: "MemberRecords");
            migrationBuilder.DropTable(name: "PipelineRunLogs");
        }
    }
}
