using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ART.BE.DL.Migrations
{
    /// <inheritdoc />
    public partial class JobRunRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Attempt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ErrorInfo",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "JobConfigJson",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Repeat",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "WorkerName",
                table: "Jobs");

            migrationBuilder.RenameColumn(
                name: "WorkerParamsJson",
                table: "Jobs",
                newName: "PayloadJson");

            migrationBuilder.RenameColumn(
                name: "StartedAt",
                table: "Jobs",
                newName: "NextRunAtUtc");

            migrationBuilder.RenameColumn(
                name: "Schedule",
                table: "Jobs",
                newName: "IsEnabled");

            migrationBuilder.RenameColumn(
                name: "RunningHost",
                table: "Jobs",
                newName: "Description");

            migrationBuilder.RenameColumn(
                name: "RestartOnFailure",
                table: "Jobs",
                newName: "AllowConcurrent");

            migrationBuilder.RenameColumn(
                name: "NextRunAt",
                table: "Jobs",
                newName: "LastRunAtUtc");

            migrationBuilder.AlterColumn<int>(
                name: "TimeoutSeconds",
                table: "Jobs",
                type: "integer",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "RetryDelaySeconds",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CronExpression",
                table: "Jobs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobType",
                table: "Jobs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "JobRuns",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobId = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Trigger = table.Column<int>(type: "integer", nullable: false),
                    JobTypeSnapshot = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PayloadSnapshotJson = table.Column<string>(type: "text", nullable: true),
                    TimeoutSecondsSnapshot = table.Column<int>(type: "integer", nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FinishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RunnerId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LogPath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Error = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ResultJson = table.Column<string>(type: "text", nullable: true),
                    RetryOfRunId = table.Column<long>(type: "bigint", nullable: true),
                    AttemptNo = table.Column<int>(type: "integer", nullable: false),
                    ActiveLockKey = table.Column<Guid>(type: "uuid", nullable: true),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobRuns_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_IsEnabled_NextRunAtUtc",
                table: "Jobs",
                columns: new[] { "IsEnabled", "NextRunAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_ActiveLockKey",
                table: "JobRuns",
                column: "ActiveLockKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_GuidId",
                table: "JobRuns",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_JobId_CreatedAt",
                table: "JobRuns",
                columns: new[] { "JobId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobRuns_Status_CreatedAt",
                table: "JobRuns",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobRuns");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_IsEnabled_NextRunAtUtc",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "JobType",
                table: "Jobs");

            migrationBuilder.RenameColumn(
                name: "PayloadJson",
                table: "Jobs",
                newName: "WorkerParamsJson");

            migrationBuilder.RenameColumn(
                name: "NextRunAtUtc",
                table: "Jobs",
                newName: "StartedAt");

            migrationBuilder.RenameColumn(
                name: "LastRunAtUtc",
                table: "Jobs",
                newName: "NextRunAt");

            migrationBuilder.RenameColumn(
                name: "IsEnabled",
                table: "Jobs",
                newName: "Schedule");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Jobs",
                newName: "RunningHost");

            migrationBuilder.RenameColumn(
                name: "AllowConcurrent",
                table: "Jobs",
                newName: "RestartOnFailure");

            migrationBuilder.AlterColumn<long>(
                name: "TimeoutSeconds",
                table: "Jobs",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<long>(
                name: "RetryDelaySeconds",
                table: "Jobs",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "CronExpression",
                table: "Jobs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Attempt",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ErrorInfo",
                table: "Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FinishedAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobConfigJson",
                table: "Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseExpiresAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Priority",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "Repeat",
                table: "Jobs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "WorkerName",
                table: "Jobs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }
    }
}
