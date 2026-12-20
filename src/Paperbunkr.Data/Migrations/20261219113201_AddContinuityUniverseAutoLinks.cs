using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddContinuityUniverseAutoLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContinuityUniverseAutoLinks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MetronUniverseId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    VerseDbUniverseId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ContinuityId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedContinuity = table.Column<bool>(type: "INTEGER", nullable: false),
                    AddedSeriesIds = table.Column<string>(type: "TEXT", nullable: false),
                    IssueCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    NeedsReview = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityUniverseAutoLinks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityUniverseAutoLinks_MetronUniverseId_VerseDbUniverseId",
                table: "ContinuityUniverseAutoLinks",
                columns: new[] { "MetronUniverseId", "VerseDbUniverseId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContinuityUniverseAutoLinks");
        }
    }
}
