using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddLevel3EntryMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "entry_id",
                table: "referrals",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "answer_data",
                table: "client_entries",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_content_type",
                table: "client_entries",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "file_key",
                table: "client_entries",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rejection_reason",
                table: "client_entries",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "reviewed_at",
                table: "client_entries",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "min_previous_campaigns",
                table: "campaign_entries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "referral_limit",
                table: "campaign_entries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "survey_data",
                table: "campaign_entries",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_referrals_entry_id",
                table: "referrals",
                column: "entry_id");

            migrationBuilder.AddForeignKey(
                name: "fk_campaign_entry_referral",
                table: "referrals",
                column: "entry_id",
                principalTable: "campaign_entries",
                principalColumn: "entry_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_campaign_entry_referral",
                table: "referrals");

            migrationBuilder.DropIndex(
                name: "IX_referrals_entry_id",
                table: "referrals");

            migrationBuilder.DropColumn(
                name: "entry_id",
                table: "referrals");

            migrationBuilder.DropColumn(
                name: "answer_data",
                table: "client_entries");

            migrationBuilder.DropColumn(
                name: "file_content_type",
                table: "client_entries");

            migrationBuilder.DropColumn(
                name: "file_key",
                table: "client_entries");

            migrationBuilder.DropColumn(
                name: "rejection_reason",
                table: "client_entries");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                table: "client_entries");

            migrationBuilder.DropColumn(
                name: "min_previous_campaigns",
                table: "campaign_entries");

            migrationBuilder.DropColumn(
                name: "referral_limit",
                table: "campaign_entries");

            migrationBuilder.DropColumn(
                name: "survey_data",
                table: "campaign_entries");
        }
    }
}
