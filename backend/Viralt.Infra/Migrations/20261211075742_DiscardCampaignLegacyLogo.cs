using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <summary>
    /// Feature 015 (research R7, data-model): the logo of a campaign always comes from its brand, so the
    /// legacy campaign logo is discarded. Data only: the <c>campaigns.logo_image</c> column is kept (always
    /// null, obsolete) and the S3 files of the old logos are not deleted.
    /// </summary>
    public partial class DiscardCampaignLegacyLogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE campaigns SET logo_image = NULL WHERE logo_image IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: the discarded legacy logos cannot be restored (the data is gone).
        }
    }
}
