using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class Teams : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "created_by_user_id",
                table: "campaigns",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "brand_write_permissions",
                columns: table => new
                {
                    brand_write_permission_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    brand_id = table.Column<long>(type: "bigint", nullable: false),
                    member_user_id = table.Column<long>(type: "bigint", nullable: false),
                    granted_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("brand_write_permissions_pkey", x => x.brand_write_permission_id);
                    table.ForeignKey(
                        name: "fk_brand_write_permission",
                        column: x => x.brand_id,
                        principalTable: "brands",
                        principalColumn: "brand_id");
                    table.ForeignKey(
                        name: "fk_user_brand_write_permission",
                        column: x => x.member_user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "team_invites",
                columns: table => new
                {
                    team_invite_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    owner_user_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    email = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    token_prefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    max_uses = table.Column<int>(type: "integer", nullable: true),
                    use_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    expires_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    accepted_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    revoked_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("team_invites_pkey", x => x.team_invite_id);
                    table.ForeignKey(
                        name: "fk_user_team_invite",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "team_members",
                columns: table => new
                {
                    team_member_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    owner_user_id = table.Column<long>(type: "bigint", nullable: false),
                    member_user_id = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    invite_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("team_members_pkey", x => x.team_member_id);
                    table.ForeignKey(
                        name: "fk_team_invite_team_member",
                        column: x => x.invite_id,
                        principalTable: "team_invites",
                        principalColumn: "team_invite_id");
                    table.ForeignKey(
                        name: "fk_user_team_member",
                        column: x => x.member_user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                    table.ForeignKey(
                        name: "fk_user_team_member_owner",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_campaigns_created_by_user_id",
                table: "campaigns",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_brand_write_permissions_member",
                table: "brand_write_permissions",
                column: "member_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_brand_write_permissions",
                table: "brand_write_permissions",
                columns: new[] { "brand_id", "member_user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_team_invites_owner",
                table: "team_invites",
                column: "owner_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_team_invites_owner_email_pending",
                table: "team_invites",
                columns: new[] { "owner_user_id", "email" },
                unique: true,
                filter: "kind = 1 AND status = 1");

            migrationBuilder.CreateIndex(
                name: "ux_team_invites_token_hash",
                table: "team_invites",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_team_members_invite_id",
                table: "team_members",
                column: "invite_id");

            migrationBuilder.CreateIndex(
                name: "ix_team_members_member",
                table: "team_members",
                column: "member_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_team_members_owner_member",
                table: "team_members",
                columns: new[] { "owner_user_id", "member_user_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_user_campaign_created_by",
                table: "campaigns",
                column: "created_by_user_id",
                principalTable: "users",
                principalColumn: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_user_campaign_created_by",
                table: "campaigns");

            migrationBuilder.DropTable(
                name: "brand_write_permissions");

            migrationBuilder.DropTable(
                name: "team_members");

            migrationBuilder.DropTable(
                name: "team_invites");

            migrationBuilder.DropIndex(
                name: "IX_campaigns_created_by_user_id",
                table: "campaigns");

            migrationBuilder.DropColumn(
                name: "created_by_user_id",
                table: "campaigns");
        }
    }
}
