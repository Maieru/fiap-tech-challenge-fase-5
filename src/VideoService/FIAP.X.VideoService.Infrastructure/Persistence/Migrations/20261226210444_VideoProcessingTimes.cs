using Microsoft.EntityFrameworkCore.Migrations;
using System;

#nullable disable

namespace FIAP.X.VideoService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VideoProcessingTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcessingFinishedAt",
                table: "videos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ProcessingStartedAt",
                table: "videos",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProcessingFinishedAt",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "ProcessingStartedAt",
                table: "videos");
        }
    }
}