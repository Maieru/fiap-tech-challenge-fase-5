using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FIAP.X.VideoService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VideoProcessingResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "videos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FrameCount",
                table: "videos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastEventId",
                table: "videos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ZipPath",
                table: "videos",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "FrameCount",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "LastEventId",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "ZipPath",
                table: "videos");
        }
    }
}
