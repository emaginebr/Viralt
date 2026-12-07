using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddTransactionalEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "email_confirmed_at",
                table: "users",
                type: "timestamp without time zone",
                nullable: true);

            // FR-005: accounts created before this feature are treated as confirmed.
            migrationBuilder.Sql("UPDATE users SET email_confirmed_at = created_at WHERE email_confirmed_at IS NULL;");

            migrationBuilder.AddColumn<DateTime>(
                name: "email_verified_at",
                table: "clients",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "language",
                table: "clients",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "email_confirmation_tokens",
                columns: table => new
                {
                    token_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    purpose = table.Column<int>(type: "integer", nullable: false),
                    user_id = table.Column<long>(type: "bigint", nullable: true),
                    client_id = table.Column<long>(type: "bigint", nullable: true),
                    email = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    used_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("email_confirmation_tokens_pkey", x => x.token_id);
                    table.ForeignKey(
                        name: "fk_client_email_confirmation_token",
                        column: x => x.client_id,
                        principalTable: "clients",
                        principalColumn: "client_id");
                    table.ForeignKey(
                        name: "fk_user_email_confirmation_token",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "email_invites",
                columns: table => new
                {
                    invite_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    campaign_id = table.Column<long>(type: "bigint", nullable: false),
                    client_id = table.Column<long>(type: "bigint", nullable: false),
                    entry_id = table.Column<long>(type: "bigint", nullable: true),
                    email = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    registered_client_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("email_invites_pkey", x => x.invite_id);
                    table.ForeignKey(
                        name: "fk_campaign_email_invite",
                        column: x => x.campaign_id,
                        principalTable: "campaigns",
                        principalColumn: "campaign_id");
                    table.ForeignKey(
                        name: "fk_campaign_entry_email_invite",
                        column: x => x.entry_id,
                        principalTable: "campaign_entries",
                        principalColumn: "entry_id");
                    table.ForeignKey(
                        name: "fk_client_email_invite",
                        column: x => x.client_id,
                        principalTable: "clients",
                        principalColumn: "client_id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_email_confirmation_tokens_client_id",
                table: "email_confirmation_tokens",
                column: "client_id");

            migrationBuilder.CreateIndex(
                name: "ix_email_confirmation_tokens_token_hash",
                table: "email_confirmation_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_email_confirmation_tokens_user_id",
                table: "email_confirmation_tokens",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_email_invites_client_id",
                table: "email_invites",
                column: "client_id");

            migrationBuilder.CreateIndex(
                name: "IX_email_invites_entry_id",
                table: "email_invites",
                column: "entry_id");

            migrationBuilder.CreateIndex(
                name: "ux_email_invites_campaign_email",
                table: "email_invites",
                columns: new[] { "campaign_id", "email" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "email_confirmation_tokens");

            migrationBuilder.DropTable(
                name: "email_invites");

            migrationBuilder.DropColumn(
                name: "email_confirmed_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "email_verified_at",
                table: "clients");

            migrationBuilder.DropColumn(
                name: "language",
                table: "clients");
        }
    }
}
