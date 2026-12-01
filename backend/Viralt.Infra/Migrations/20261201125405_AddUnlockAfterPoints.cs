using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <summary>
    /// Feature 005 (research R2): "liberar após N pontos" of an entry method. 0 = available from the start.
    /// </summary>
    public partial class AddUnlockAfterPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "unlock_after_points",
                table: "campaign_entries",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "unlock_after_points",
                table: "campaign_entries");
        }
    }
}
