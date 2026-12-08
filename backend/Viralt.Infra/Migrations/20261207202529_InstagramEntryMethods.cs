using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class InstagramEntryMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "min_mentions",
                table: "campaign_entries",
                type: "integer",
                nullable: true);

            // Feature 011 (FR-007, research R10): "Seguir perfil" (2) is once only. Old daily follow
            // entries stop being daily; completions and points already earned are kept untouched.
            migrationBuilder.Sql("UPDATE campaign_entries SET daily = false WHERE entry_type = 2 AND daily = true;");

            // Every Instagram action (2, 52–57) is honor system: no proof/verification mode.
            migrationBuilder.Sql("UPDATE campaign_entries SET require_verification = false WHERE entry_type IN (2, 52, 53, 54, 55, 56, 57);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "min_mentions",
                table: "campaign_entries");
        }
    }
}
