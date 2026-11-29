using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    user_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    failed_login_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    lockout_until = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    last_login_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("users_pkey", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "password_reset_tokens",
                columns: table => new
                {
                    password_reset_token_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    used_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("password_reset_tokens_pkey", x => x.password_reset_token_id);
                    table.ForeignKey(
                        name: "fk_user_password_reset_token",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_webhooks_user_id",
                table: "webhooks",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_campaigns_user_id",
                table: "campaigns",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_brands_user_id",
                table: "brands",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_tokens_token_hash",
                table: "password_reset_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_password_reset_tokens_user_id",
                table: "password_reset_tokens",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);

            // Research R5: campaigns, brands and webhooks used to store the id of the legacy external auth service, which has
            // no row in the new "users" table. Delete those orphans and every dependent row before
            // the FKs are created (acceptable only because the system is not in production). Rows
            // already reassigned to an existing user (quickstart, optional SQL) are kept.
            migrationBuilder.Sql(@"
CREATE TEMP TABLE tmp_orphan_campaigns AS
    SELECT c.campaign_id FROM campaigns c
    WHERE NOT EXISTS (SELECT 1 FROM users u WHERE u.user_id = c.user_id);

CREATE TEMP TABLE tmp_orphan_clients AS
    SELECT cl.client_id FROM clients cl
    WHERE cl.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);

DELETE FROM votes
    WHERE submission_id IN (
        SELECT s.submission_id FROM submissions s
        WHERE s.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns)
           OR s.client_id IN (SELECT client_id FROM tmp_orphan_clients));
DELETE FROM submissions
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns)
       OR client_id IN (SELECT client_id FROM tmp_orphan_clients);
DELETE FROM referrals
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns)
       OR referrer_client_id IN (SELECT client_id FROM tmp_orphan_clients)
       OR referred_client_id IN (SELECT client_id FROM tmp_orphan_clients);
DELETE FROM winners
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns)
       OR client_id IN (SELECT client_id FROM tmp_orphan_clients)
       OR prize_id IN (SELECT p.prize_id FROM prizes p WHERE p.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns));
DELETE FROM client_rewards
    WHERE client_id IN (SELECT client_id FROM tmp_orphan_clients)
       OR reward_id IN (SELECT r.reward_id FROM unlock_rewards r WHERE r.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns));
DELETE FROM client_entries
    WHERE client_id IN (SELECT client_id FROM tmp_orphan_clients)
       OR entry_id IN (SELECT e.entry_id FROM campaign_entries e WHERE e.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns));
UPDATE clients SET referred_by_client_id = NULL
    WHERE referred_by_client_id IN (SELECT client_id FROM tmp_orphan_clients);
DELETE FROM clients
    WHERE client_id IN (SELECT client_id FROM tmp_orphan_clients);
DELETE FROM campaign_entry_options
    WHERE entry_id IN (SELECT e.entry_id FROM campaign_entries e WHERE e.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns));
DELETE FROM campaign_entries
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);
DELETE FROM campaign_field_options
    WHERE field_id IN (SELECT f.field_id FROM campaign_fields f WHERE f.campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns));
DELETE FROM campaign_fields
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);
DELETE FROM prizes
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);
DELETE FROM unlock_rewards
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);
DELETE FROM campaign_views
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);
DELETE FROM campaigns
    WHERE campaign_id IN (SELECT campaign_id FROM tmp_orphan_campaigns);

UPDATE campaigns SET brand_id = NULL
    WHERE brand_id IN (
        SELECT b.brand_id FROM brands b
        WHERE NOT EXISTS (SELECT 1 FROM users u WHERE u.user_id = b.user_id));
DELETE FROM brands b
    WHERE NOT EXISTS (SELECT 1 FROM users u WHERE u.user_id = b.user_id);

DELETE FROM webhooks w
    WHERE NOT EXISTS (SELECT 1 FROM users u WHERE u.user_id = w.user_id);

DROP TABLE tmp_orphan_clients;
DROP TABLE tmp_orphan_campaigns;");

            migrationBuilder.AddForeignKey(
                name: "fk_user_brand",
                table: "brands",
                column: "user_id",
                principalTable: "users",
                principalColumn: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_user_campaign",
                table: "campaigns",
                column: "user_id",
                principalTable: "users",
                principalColumn: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_user_webhook",
                table: "webhooks",
                column: "user_id",
                principalTable: "users",
                principalColumn: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_user_brand",
                table: "brands");

            migrationBuilder.DropForeignKey(
                name: "fk_user_campaign",
                table: "campaigns");

            migrationBuilder.DropForeignKey(
                name: "fk_user_webhook",
                table: "webhooks");

            migrationBuilder.DropTable(
                name: "password_reset_tokens");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropIndex(
                name: "IX_webhooks_user_id",
                table: "webhooks");

            migrationBuilder.DropIndex(
                name: "IX_campaigns_user_id",
                table: "campaigns");

            migrationBuilder.DropIndex(
                name: "IX_brands_user_id",
                table: "brands");
        }
    }
}
