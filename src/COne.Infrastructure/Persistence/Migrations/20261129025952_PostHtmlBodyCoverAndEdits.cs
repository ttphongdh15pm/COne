using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostHtmlBodyCoverAndEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "body_markdown",
                table: "posts",
                newName: "body_text");

            migrationBuilder.AddColumn<string>(
                name: "body_html",
                table: "posts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "cover_image_key",
                table: "posts",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "edited_at",
                table: "posts",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "body_html",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "cover_image_key",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "edited_at",
                table: "posts");

            migrationBuilder.RenameColumn(
                name: "body_text",
                table: "posts",
                newName: "body_markdown");
        }
    }
}
