using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class AddCampaignBackgroundOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "bg_image_mode",
                table: "campaigns",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<short>(
                name: "bg_overlay",
                table: "campaigns",
                type: "smallint",
                nullable: false,
                defaultValue: (short)2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "bg_image_mode",
                table: "campaigns");

            migrationBuilder.DropColumn(
                name: "bg_overlay",
                table: "campaigns");
        }
    }
}
