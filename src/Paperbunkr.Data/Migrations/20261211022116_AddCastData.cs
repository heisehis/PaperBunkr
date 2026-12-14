using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCastData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CastShowFactsRow",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "CastShowMissing",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "CastSpoilerSafeBio",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "EntityAliases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityAliases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntityCatalogIssues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalIssueId = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalSeriesId = table.Column<int>(type: "INTEGER", nullable: true),
                    SeriesName = table.Column<string>(type: "TEXT", nullable: false),
                    SeriesStartYear = table.Column<int>(type: "INTEGER", nullable: true),
                    Number = table.Column<string>(type: "TEXT", nullable: false),
                    CoverDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    StoreDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ImageUrl = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityCatalogIssues", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntityFacts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    FactKind = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: false),
                    Detail = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityFacts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntityPageStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    EntityId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsPinned = table.Column<bool>(type: "INTEGER", nullable: false),
                    Edited = table.Column<int>(type: "INTEGER", nullable: false),
                    FactsCheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CatalogCheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CatalogTotal = table.Column<int>(type: "INTEGER", nullable: true),
                    CatalogNextPage = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityPageStates", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityAliases_Kind_EntityId",
                table: "EntityAliases",
                columns: new[] { "Kind", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_EntityAliases_Kind_Name",
                table: "EntityAliases",
                columns: new[] { "Kind", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityCatalogIssues_Kind_EntityId_Provider_ExternalIssueId",
                table: "EntityCatalogIssues",
                columns: new[] { "Kind", "EntityId", "Provider", "ExternalIssueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityFacts_Kind_EntityId",
                table: "EntityFacts",
                columns: new[] { "Kind", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_EntityPageStates_Kind_EntityId",
                table: "EntityPageStates",
                columns: new[] { "Kind", "EntityId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntityAliases");

            migrationBuilder.DropTable(
                name: "EntityCatalogIssues");

            migrationBuilder.DropTable(
                name: "EntityFacts");

            migrationBuilder.DropTable(
                name: "EntityPageStates");

            migrationBuilder.DropColumn(
                name: "CastShowFactsRow",
                table: "AppSettings");

            migrationBuilder.DropColumn(
                name: "CastShowMissing",
                table: "AppSettings");

            migrationBuilder.DropColumn(
                name: "CastSpoilerSafeBio",
                table: "AppSettings");
        }
    }
}
