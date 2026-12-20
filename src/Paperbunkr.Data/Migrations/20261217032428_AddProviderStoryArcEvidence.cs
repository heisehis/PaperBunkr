using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderStoryArcEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IssueProviderStoryArcEvidence",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IssueId = table.Column<int>(type: "INTEGER", nullable: false),
                    Provider = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalStoryArcId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssueProviderStoryArcEvidence", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssueProviderStoryArcEvidence_Issues_IssueId",
                        column: x => x.IssueId,
                        principalTable: "Issues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IssueProviderStoryArcEvidence_IssueId_Provider_ExternalStoryArcId",
                table: "IssueProviderStoryArcEvidence",
                columns: new[] { "IssueId", "Provider", "ExternalStoryArcId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssueProviderStoryArcEvidence_Provider_ExternalStoryArcId",
                table: "IssueProviderStoryArcEvidence",
                columns: new[] { "Provider", "ExternalStoryArcId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IssueProviderStoryArcEvidence");
        }
    }
}
