using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVerseDbIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VerseDbArcId",
                table: "StoryEvents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Format",
                table: "Series",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Medium",
                table: "Series",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PublicationType",
                table: "Series",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerseDbIssueId",
                table: "ReadingListItemSources",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerseDbSeriesId",
                table: "ReadingListItemSources",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsUserEdited",
                table: "EntityFacts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SourceProvider",
                table: "EntityFacts",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VerseDbArcId",
                table: "StoryEvents");

            migrationBuilder.DropColumn(
                name: "Format",
                table: "Series");

            migrationBuilder.DropColumn(
                name: "Medium",
                table: "Series");

            migrationBuilder.DropColumn(
                name: "PublicationType",
                table: "Series");

            migrationBuilder.DropColumn(
                name: "VerseDbIssueId",
                table: "ReadingListItemSources");

            migrationBuilder.DropColumn(
                name: "VerseDbSeriesId",
                table: "ReadingListItemSources");

            migrationBuilder.DropColumn(
                name: "IsUserEdited",
                table: "EntityFacts");

            migrationBuilder.DropColumn(
                name: "SourceProvider",
                table: "EntityFacts");
        }
    }
}
