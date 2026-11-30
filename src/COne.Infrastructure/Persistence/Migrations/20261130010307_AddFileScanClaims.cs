using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace COne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFileScanClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_file_scans_pending",
                table: "file_scans");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "claimed_until",
                table: "file_scans",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_attempt_at",
                table: "file_scans",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "queued_at",
                table: "file_scans",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.CreateIndex(
                name: "ix_file_scans_queued",
                table: "file_scans",
                column: "queued_at",
                filter: "status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "ix_file_scans_status",
                table: "file_scans",
                columns: new[] { "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_file_scans_queued",
                table: "file_scans");

            migrationBuilder.DropIndex(
                name: "ix_file_scans_status",
                table: "file_scans");

            migrationBuilder.DropColumn(
                name: "claimed_until",
                table: "file_scans");

            migrationBuilder.DropColumn(
                name: "last_attempt_at",
                table: "file_scans");

            migrationBuilder.DropColumn(
                name: "queued_at",
                table: "file_scans");

            migrationBuilder.CreateIndex(
                name: "ix_file_scans_pending",
                table: "file_scans",
                column: "created_at",
                filter: "status = 'Pending'");
        }
    }
}
