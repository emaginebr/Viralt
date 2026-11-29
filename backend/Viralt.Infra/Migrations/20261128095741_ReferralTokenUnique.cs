using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class ReferralTokenUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_clients_campaign_id",
                table: "clients");

            // Backfill: every participant needs a public referral code before the column becomes
            // NOT NULL. Empty codes and codes duplicated inside the same campaign (the old 8-char
            // generator was not checked for uniqueness) get a new random 16-char code.
            migrationBuilder.Sql(@"
UPDATE clients
SET referral_token = substr(md5(random()::text || client_id::text || clock_timestamp()::text), 1, 16)
WHERE referral_token IS NULL OR btrim(referral_token) = '';

UPDATE clients
SET referral_token = substr(md5(random()::text || client_id::text || clock_timestamp()::text), 1, 16)
WHERE client_id IN (
    SELECT client_id FROM (
        SELECT client_id,
               row_number() OVER (PARTITION BY campaign_id, referral_token ORDER BY client_id) AS rn
        FROM clients
    ) ranked
    WHERE ranked.rn > 1
);");

            migrationBuilder.AlterColumn<string>(
                name: "referral_token",
                table: "clients",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_clients_campaign_referral",
                table: "clients",
                columns: new[] { "campaign_id", "referral_token" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_clients_campaign_referral",
                table: "clients");

            migrationBuilder.AlterColumn<string>(
                name: "referral_token",
                table: "clients",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.CreateIndex(
                name: "IX_clients_campaign_id",
                table: "clients",
                column: "campaign_id");
        }
    }
}
