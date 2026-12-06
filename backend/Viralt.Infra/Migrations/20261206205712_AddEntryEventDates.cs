using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddEntryEventDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "event_end_at",
                table: "campaign_entries",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "event_start_at",
                table: "campaign_entries",
                type: "timestamp without time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "event_end_at",
                table: "campaign_entries");

            migrationBuilder.DropColumn(
                name: "event_start_at",
                table: "campaign_entries");
        }
    }
}
