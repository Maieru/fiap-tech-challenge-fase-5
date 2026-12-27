using Microsoft.EntityFrameworkCore.Migrations;
using System;

#nullable disable

namespace FIAP.X.VideoService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VideoFailureEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EmailAttempts",
                table: "videos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EmailSentAt",
                table: "videos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextEmailAttemptAt",
                table: "videos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotificationEmail",
                table: "videos",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_videos_NextEmailAttemptAt",
                table: "videos",
                column: "NextEmailAttemptAt",
                filter: "\"NextEmailAttemptAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_videos_NextEmailAttemptAt",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "EmailAttempts",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "EmailSentAt",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "NextEmailAttemptAt",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "NotificationEmail",
                table: "videos");
        }
    }
}