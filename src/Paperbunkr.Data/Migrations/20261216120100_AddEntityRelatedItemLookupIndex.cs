using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEntityRelatedItemLookupIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_EntityRelatedItems_EntityRelatedListId_Generation_PageNumber",
                table: "EntityRelatedItems",
                columns: new[] { "EntityRelatedListId", "Generation", "PageNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntityRelatedItems_EntityRelatedListId_Generation_PageNumber",
                table: "EntityRelatedItems");
        }
    }
}
