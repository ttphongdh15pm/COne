using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityCoverImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cover_image_key",
                table: "communities",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cover_image_key",
                table: "communities");
        }
    }
}
