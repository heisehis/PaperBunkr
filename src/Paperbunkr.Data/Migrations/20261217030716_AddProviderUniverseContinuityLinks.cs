using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderUniverseContinuityLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContinuityUniverseLinkDismissals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MetronUniverseId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    VerseDbUniverseId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    DismissedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityUniverseLinkDismissals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IssueUniverseEvidence",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IssueId = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalUniverseId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssueUniverseEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssueUniverseEvidence_Issues_IssueId",
                        column: x => x.IssueId,
                        principalTable: "Issues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityUniverseLinkDismissals_MetronUniverseId_VerseDbUniverseId",
                table: "ContinuityUniverseLinkDismissals",
                columns: new[] { "MetronUniverseId", "VerseDbUniverseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssueUniverseEvidence_IssueId_Provider_ExternalUniverseId",
                table: "IssueUniverseEvidence",
                columns: new[] { "IssueId", "Provider", "ExternalUniverseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssueUniverseEvidence_Provider_ExternalUniverseId",
                table: "IssueUniverseEvidence",
                columns: new[] { "Provider", "ExternalUniverseId" });

            // Preserve existing Metron continuity identities in the provider-scoped identity
            // table. Only migrate canonical positive integer IDs that identify exactly one
            // local continuity; ambiguous or malformed legacy values remain available through
            // the legacy MetronId column and can be resolved manually.
            migrationBuilder.Sql("""
                INSERT INTO ComicMetadataExternalIds (EntityKind, EntityId, Provider, ExternalId)
                SELECT 7, c.Id, 1, c.MetronId
                FROM Continuities c
                WHERE c.MetronId IS NOT NULL
                  AND c.MetronId <> ''
                  AND c.MetronId NOT GLOB '*[^0-9]*'
                  AND CAST(c.MetronId AS INTEGER) > 0
                  AND CAST(CAST(c.MetronId AS INTEGER) AS TEXT) = c.MetronId
                  AND (SELECT COUNT(*) FROM Continuities same_id WHERE same_id.MetronId = c.MetronId) = 1
                  AND NOT EXISTS (
                      SELECT 1 FROM ComicMetadataExternalIds e
                      WHERE e.EntityKind = 7 AND e.EntityId = c.Id AND e.Provider = 1
                  )
                  AND NOT EXISTS (
                      SELECT 1 FROM ComicMetadataExternalIds e
                      WHERE e.EntityKind = 7 AND e.Provider = 1 AND e.ExternalId = c.MetronId
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContinuityUniverseLinkDismissals");

            migrationBuilder.DropTable(
                name: "IssueUniverseEvidence");
        }
    }
}
