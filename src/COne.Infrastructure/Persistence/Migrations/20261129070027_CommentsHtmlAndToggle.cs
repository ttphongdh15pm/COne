using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CommentsHtmlAndToggle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "body_markdown",
                table: "comments",
                newName: "body_html");

            migrationBuilder.AddColumn<bool>(
                name: "comments_disabled",
                table: "posts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "edited_at",
                table: "comments",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "comments_disabled",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "edited_at",
                table: "comments");

            migrationBuilder.RenameColumn(
                name: "body_html",
                table: "comments",
                newName: "body_markdown");
        }
    }
}
