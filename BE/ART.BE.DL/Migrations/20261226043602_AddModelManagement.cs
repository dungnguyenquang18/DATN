using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ART.BE.DL.Migrations
{
    /// <inheritdoc />
    public partial class AddModelManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AucRoc",
                table: "ModelVersions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "ModelVersions",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "F1",
                table: "ModelVersions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "ModelVersions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ModelKey",
                table: "ModelVersions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModelType",
                table: "ModelVersions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Precision",
                table: "ModelVersions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Recall",
                table: "ModelVersions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "RecommendedThreshold",
                table: "ModelVersions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sha256",
                table: "ModelVersions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModelActivations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModelVersionId = table.Column<long>(type: "bigint", nullable: false),
                    PreviousModelVersionId = table.Column<long>(type: "bigint", nullable: true),
                    IsRollback = table.Column<bool>(type: "boolean", nullable: false),
                    GuidId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    LastModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelActivations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelActivations_ModelVersions_ModelVersionId",
                        column: x => x.ModelVersionId,
                        principalTable: "ModelVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModelActivations_ModelVersions_PreviousModelVersionId",
                        column: x => x.PreviousModelVersionId,
                        principalTable: "ModelVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ModelActivations_GuidId",
                table: "ModelActivations",
                column: "GuidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelActivations_ModelVersionId",
                table: "ModelActivations",
                column: "ModelVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelActivations_PreviousModelVersionId",
                table: "ModelActivations",
                column: "PreviousModelVersionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModelActivations");

            migrationBuilder.DropColumn(
                name: "AucRoc",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "F1",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "ModelKey",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "ModelType",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "Precision",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "Recall",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "RecommendedThreshold",
                table: "ModelVersions");

            migrationBuilder.DropColumn(
                name: "Sha256",
                table: "ModelVersions");
        }
    }
}
