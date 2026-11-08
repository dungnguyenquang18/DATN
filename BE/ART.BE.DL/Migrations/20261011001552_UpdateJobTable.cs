using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ART.BE.DL.Migrations
{
    /// <inheritdoc />
    public partial class UpdateJobTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "StartTime",
                table: "Jobs",
                newName: "StartedAt");

            migrationBuilder.RenameColumn(
                name: "RestartOnError",
                table: "Jobs",
                newName: "RestartOnFailure");

            migrationBuilder.RenameColumn(
                name: "JobDataJson",
                table: "Jobs",
                newName: "WorkerParamsJson");

            migrationBuilder.RenameColumn(
                name: "EndTime",
                table: "Jobs",
                newName: "NextRunAt");

            migrationBuilder.AddColumn<int>(
                name: "Attempt",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "CronExpression",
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
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "MaxRetries",
                table: "Jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "RetryDelaySeconds",
                table: "Jobs",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RunningHost",
                table: "Jobs",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TimeoutSeconds",
                table: "Jobs",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Attempt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "CronExpression",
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
                name: "MaxRetries",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "RetryDelaySeconds",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "RunningHost",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "TimeoutSeconds",
                table: "Jobs");

            migrationBuilder.RenameColumn(
                name: "WorkerParamsJson",
                table: "Jobs",
                newName: "JobDataJson");

            migrationBuilder.RenameColumn(
                name: "StartedAt",
                table: "Jobs",
                newName: "StartTime");

            migrationBuilder.RenameColumn(
                name: "RestartOnFailure",
                table: "Jobs",
                newName: "RestartOnError");

            migrationBuilder.RenameColumn(
                name: "NextRunAt",
                table: "Jobs",
                newName: "EndTime");
        }
    }
}
