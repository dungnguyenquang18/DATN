using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ART.BE.DL.Migrations
{
    /// <inheritdoc />
    public partial class AddMonitoringDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AlertPolicies",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Mode = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<double>(type: "double precision", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ExternalId = table.Column<int>(type: "integer", nullable: false),
                    Ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    Hostname = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsMonitored = table.Column<bool>(type: "boolean", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LogDictionaries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Version = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ConceptCount = table.Column<int>(type: "integer", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogDictionaries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LogWindows",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeviceId = table.Column<long>(type: "bigint", nullable: false),
                    WindowStartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WindowEndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Tokens = table.Column<int[]>(type: "integer[]", nullable: false),
                    TokenCount = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<bool>(type: "boolean", nullable: true),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogWindows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LogWindows_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LogTemplates",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DictionaryId = table.Column<long>(type: "bigint", nullable: false),
                    ConceptId = table.Column<int>(type: "integer", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LogTemplates_LogDictionaries_DictionaryId",
                        column: x => x.DictionaryId,
                        principalTable: "LogDictionaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModelVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ArtPath = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    LgbmPath = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    CombineWeight = table.Column<double>(type: "double precision", nullable: false),
                    DictionaryId = table.Column<long>(type: "bigint", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelVersions_LogDictionaries_DictionaryId",
                        column: x => x.DictionaryId,
                        principalTable: "LogDictionaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InferenceRuns",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WindowStartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    WindowEndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FinishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Error = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ModelVersionId = table.Column<long>(type: "bigint", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InferenceRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InferenceRuns_ModelVersions_ModelVersionId",
                        column: x => x.ModelVersionId,
                        principalTable: "ModelVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeviceQualities",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RunId = table.Column<long>(type: "bigint", nullable: false),
                    DeviceId = table.Column<long>(type: "bigint", nullable: false),
                    LogCount = table.Column<int>(type: "integer", nullable: false),
                    UnkRate = table.Column<double>(type: "double precision", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceQualities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceQualities_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeviceQualities_InferenceRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "InferenceRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Predictions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RunId = table.Column<long>(type: "bigint", nullable: false),
                    DeviceId = table.Column<long>(type: "bigint", nullable: false),
                    PArt = table.Column<double>(type: "double precision", nullable: false),
                    PLgbm = table.Column<double>(type: "double precision", nullable: true),
                    PCombined = table.Column<double>(type: "double precision", nullable: false),
                    IsAlert = table.Column<bool>(type: "boolean", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Predictions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Predictions_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Predictions_InferenceRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "InferenceRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RunQualities",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RunId = table.Column<long>(type: "bigint", nullable: false),
                    TotalLogs = table.Column<long>(type: "bigint", nullable: false),
                    UnkRate = table.Column<double>(type: "double precision", nullable: false),
                    Psi = table.Column<double>(type: "double precision", nullable: true),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RunQualities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RunQualities_InferenceRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "InferenceRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PredictionCauses",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PredictionId = table.Column<long>(type: "bigint", nullable: false),
                    Rank = table.Column<short>(type: "smallint", nullable: false),
                    ConceptId = table.Column<int>(type: "integer", nullable: false),
                    Ct = table.Column<double>(type: "double precision", nullable: false),
                    Occurrences = table.Column<int>(type: "integer", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PredictionCauses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PredictionCauses_Predictions_PredictionId",
                        column: x => x.PredictionId,
                        principalTable: "Predictions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AlertPolicies_GuidId",
                table: "AlertPolicies",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceQualities_DeviceId",
                table: "DeviceQualities",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceQualities_GuidId",
                table: "DeviceQualities",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceQualities_RunId_DeviceId",
                table: "DeviceQualities",
                columns: new[] { "RunId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_ExternalId",
                table: "Devices",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_GuidId",
                table: "Devices",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_Ip",
                table: "Devices",
                column: "Ip",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_IsMonitored",
                table: "Devices",
                column: "IsMonitored");

            migrationBuilder.CreateIndex(
                name: "IX_InferenceRuns_GuidId",
                table: "InferenceRuns",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InferenceRuns_ModelVersionId",
                table: "InferenceRuns",
                column: "ModelVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_InferenceRuns_Status_WindowEndUtc",
                table: "InferenceRuns",
                columns: new[] { "Status", "WindowEndUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InferenceRuns_WindowEndUtc",
                table: "InferenceRuns",
                column: "WindowEndUtc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogDictionaries_GuidId",
                table: "LogDictionaries",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogDictionaries_Version",
                table: "LogDictionaries",
                column: "Version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogTemplates_DictionaryId_ConceptId",
                table: "LogTemplates",
                columns: new[] { "DictionaryId", "ConceptId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogTemplates_GuidId",
                table: "LogTemplates",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogWindows_DeviceId_WindowEndUtc",
                table: "LogWindows",
                columns: new[] { "DeviceId", "WindowEndUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogWindows_GuidId",
                table: "LogWindows",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogWindows_WindowEndUtc",
                table: "LogWindows",
                column: "WindowEndUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ModelVersions_DictionaryId",
                table: "ModelVersions",
                column: "DictionaryId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelVersions_GuidId",
                table: "ModelVersions",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelVersions_IsActive",
                table: "ModelVersions",
                column: "IsActive",
                unique: true,
                filter: "\"IsActive\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_ModelVersions_Name",
                table: "ModelVersions",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PredictionCauses_GuidId",
                table: "PredictionCauses",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PredictionCauses_PredictionId_Rank",
                table: "PredictionCauses",
                columns: new[] { "PredictionId", "Rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_DeviceId",
                table: "Predictions",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_GuidId",
                table: "Predictions",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_RunId_DeviceId",
                table: "Predictions",
                columns: new[] { "RunId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Predictions_RunId_PCombined",
                table: "Predictions",
                columns: new[] { "RunId", "PCombined" });

            migrationBuilder.CreateIndex(
                name: "IX_RunQualities_GuidId",
                table: "RunQualities",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RunQualities_RunId",
                table: "RunQualities",
                column: "RunId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AlertPolicies");

            migrationBuilder.DropTable(
                name: "DeviceQualities");

            migrationBuilder.DropTable(
                name: "LogTemplates");

            migrationBuilder.DropTable(
                name: "LogWindows");

            migrationBuilder.DropTable(
                name: "PredictionCauses");

            migrationBuilder.DropTable(
                name: "RunQualities");

            migrationBuilder.DropTable(
                name: "Predictions");

            migrationBuilder.DropTable(
                name: "Devices");

            migrationBuilder.DropTable(
                name: "InferenceRuns");

            migrationBuilder.DropTable(
                name: "ModelVersions");

            migrationBuilder.DropTable(
                name: "LogDictionaries");
        }
    }
}
