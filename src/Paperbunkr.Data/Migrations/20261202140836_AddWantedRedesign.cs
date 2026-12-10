using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Paperbunkr.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWantedRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PauseWhenEnded",
                table: "WatchedSeries",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "PausedReason",
                table: "WatchedSeries",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "StopAfterIssue",
                table: "WatchedSeries",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SeriesType",
                table: "ReleaseSeries",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ReleaseSeries",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "PullListReleases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceCurrency",
                table: "PullListReleases",
                type: "TEXT",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PriceFetchedAt",
                table: "PullListReleases",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WantedDownloadHintDismissed",
                table: "AppSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PauseWhenEnded",
                table: "WatchedSeries");

            migrationBuilder.DropColumn(
                name: "PausedReason",
                table: "WatchedSeries");

            migrationBuilder.DropColumn(
                name: "StopAfterIssue",
                table: "WatchedSeries");

            migrationBuilder.DropColumn(
                name: "SeriesType",
                table: "ReleaseSeries");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ReleaseSeries");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "PullListReleases");

            migrationBuilder.DropColumn(
                name: "PriceCurrency",
                table: "PullListReleases");

            migrationBuilder.DropColumn(
                name: "PriceFetchedAt",
                table: "PullListReleases");

            migrationBuilder.DropColumn(
                name: "WantedDownloadHintDismissed",
                table: "AppSettings");
        }
    }
}
