using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniquePostAnnouncement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ux_notifications_post_announcement",
                table: "notifications",
                columns: new[] { "user_id", "target_id" },
                unique: true,
                filter: "type IN ('post.published', 'post.important', 'post.urgent')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_notifications_post_announcement",
                table: "notifications");
        }
    }
}
