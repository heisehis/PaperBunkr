using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    public partial class AddEntityProfileProvenanceAndRelationships : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SourceKind",
                table: "EntityFacts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Count",
                table: "EntityFacts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LanguageCode",
                table: "EntityFacts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOriginalLanguage",
                table: "EntityFacts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("UPDATE EntityFacts SET SourceKind = CASE WHEN SourceProvider IS NOT NULL THEN 1 ELSE 0 END;");
            migrationBuilder.Sql("CREATE TEMP TABLE __EntityFactPositionFix (Id INTEGER NOT NULL PRIMARY KEY, ResolvedPosition INTEGER NOT NULL);");
            migrationBuilder.Sql("INSERT INTO __EntityFactPositionFix (Id, ResolvedPosition) SELECT Id, ResolvedPosition FROM (SELECT Id, Position, ROW_NUMBER() OVER (PARTITION BY Kind, EntityId, FactKind, SourceKind, COALESCE(SourceProvider, -1) ORDER BY Position, Id) - 1 AS ResolvedPosition, COUNT(*) OVER (PARTITION BY Kind, EntityId, FactKind, SourceKind, COALESCE(SourceProvider, -1)) AS GroupCount FROM EntityFacts) WHERE GroupCount > 1 AND Position <> ResolvedPosition;");
            migrationBuilder.Sql("UPDATE EntityFacts SET Position = (SELECT ResolvedPosition FROM __EntityFactPositionFix WHERE __EntityFactPositionFix.Id = EntityFacts.Id) WHERE Id IN (SELECT Id FROM __EntityFactPositionFix);");
            migrationBuilder.Sql("DROP TABLE __EntityFactPositionFix;");

            migrationBuilder.CreateIndex(
                name: "IX_EntityFacts_Kind_EntityId_FactKind_SourceKind_Position",
                table: "EntityFacts",
                columns: new[] { "Kind", "EntityId", "FactKind", "SourceKind", "Position" },
                unique: true,
                filter: "\"SourceKind\" <> 1");

            migrationBuilder.CreateIndex(
                name: "IX_EntityFacts_Kind_EntityId_FactKind_SourceKind_SourceProvider_Position",
                table: "EntityFacts",
                columns: new[] { "Kind", "EntityId", "FactKind", "SourceKind", "SourceProvider", "Position" },
                unique: true,
                filter: "\"SourceKind\" = 1");

            migrationBuilder.CreateTable(
                name: "EntityRelatedLists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OwnerKind = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerId = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<int>(type: "INTEGER", nullable: false),
                    Relation = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalOwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    CurrentGeneration = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    CompleteGeneration = table.Column<int>(type: "INTEGER", nullable: true),
                    PendingGeneration = table.Column<int>(type: "INTEGER", nullable: true),
                    Total = table.Column<int>(type: "INTEGER", nullable: true),
                    NextPage = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false, defaultValue: 0),
                    LastAttemptAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityRelatedLists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EntityRelatedPages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EntityRelatedListId = table.Column<int>(type: "INTEGER", nullable: false),
                    Generation = table.Column<int>(type: "INTEGER", nullable: false),
                    PageNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestPage = table.Column<string>(type: "TEXT", nullable: true),
                    NextPage = table.Column<string>(type: "TEXT", nullable: true),
                    Total = table.Column<int>(type: "INTEGER", nullable: true),
                    ETag = table.Column<string>(type: "TEXT", nullable: true),
                    FetchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    FreshUntil = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    NoCache = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    MustRevalidate = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityRelatedPages", x => x.Id);
                    table.UniqueConstraint("AK_EntityRelatedPages_EntityRelatedListId_Generation_PageNumber",
                        x => new { x.EntityRelatedListId, x.Generation, x.PageNumber });
                    table.ForeignKey(
                        name: "FK_EntityRelatedPages_EntityRelatedLists_EntityRelatedListId",
                        column: x => x.EntityRelatedListId,
                        principalTable: "EntityRelatedLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EntityRelatedItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EntityRelatedListId = table.Column<int>(type: "INTEGER", nullable: false),
                    Generation = table.Column<int>(type: "INTEGER", nullable: false),
                    PageNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalId = table.Column<string>(type: "TEXT", nullable: false),
                    RelatedEntityKind = table.Column<int>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Detail = table.Column<string>(type: "TEXT", nullable: true),
                    ImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                    Url = table.Column<string>(type: "TEXT", nullable: true),
                    Role = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityRelatedItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityRelatedItems_EntityRelatedPages_EntityRelatedListId_Generation_PageNumber",
                        columns: x => new { x.EntityRelatedListId, x.Generation, x.PageNumber },
                        principalTable: "EntityRelatedPages",
                        principalColumns: new[] { "EntityRelatedListId", "Generation", "PageNumber" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityRelatedLists_OwnerKind_OwnerId_Provider_Relation_ExternalOwnerId",
                table: "EntityRelatedLists",
                columns: new[] { "OwnerKind", "OwnerId", "Provider", "Relation", "ExternalOwnerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityRelatedItems_EntityRelatedListId_Generation_Position",
                table: "EntityRelatedItems",
                columns: new[] { "EntityRelatedListId", "Generation", "Position" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EntityRelatedItems");
            migrationBuilder.DropTable(name: "EntityRelatedPages");
            migrationBuilder.DropTable(name: "EntityRelatedLists");

            migrationBuilder.DropIndex(
                name: "IX_EntityFacts_Kind_EntityId_FactKind_SourceKind_Position",
                table: "EntityFacts");

            migrationBuilder.DropIndex(
                name: "IX_EntityFacts_Kind_EntityId_FactKind_SourceKind_SourceProvider_Position",
                table: "EntityFacts");

            migrationBuilder.DropColumn(name: "Count", table: "EntityFacts");
            migrationBuilder.DropColumn(name: "IsOriginalLanguage", table: "EntityFacts");
            migrationBuilder.DropColumn(name: "LanguageCode", table: "EntityFacts");
            migrationBuilder.DropColumn(name: "SourceKind", table: "EntityFacts");
        }
    }
}
