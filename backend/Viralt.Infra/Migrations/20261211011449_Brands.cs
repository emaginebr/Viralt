using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class Brands : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_brands_user_id",
                table: "brands");

            migrationBuilder.AddColumn<bool>(
                name: "use_brand_profile",
                table: "campaign_entries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "contact_email",
                table: "brands",
                type: "character varying(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "show_contact_email",
                table: "brands",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "updated_at",
                table: "brands",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "website_url",
                table: "brands",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "brand_profiles",
                columns: table => new
                {
                    brand_profile_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    brand_id = table.Column<long>(type: "bigint", nullable: false),
                    network = table.Column<int>(type: "integer", nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    label = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("brand_profiles_pkey", x => x.brand_profile_id);
                    table.ForeignKey(
                        name: "fk_brand_profile",
                        column: x => x.brand_id,
                        principalTable: "brands",
                        principalColumn: "brand_id");
                });

            // Research R10 / T008: existing slugs may repeat per user (no unique index before this
            // migration). Duplicates after the first get "-{brand_id}" so the unique index can be created.
            migrationBuilder.Sql(SQL_DEDUPLICATE_SLUGS);

            migrationBuilder.CreateIndex(
                name: "ux_brands_user_slug",
                table: "brands",
                columns: new[] { "user_id", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_brand_profiles_brand_network",
                table: "brand_profiles",
                columns: new[] { "brand_id", "network" },
                unique: true,
                filter: "network <> 99");

            // Research R10 (FR-017, SC-002, SC-004): data of the accounts that already have campaigns.
            // Every statement is idempotent (safe in an idempotent script or when re-run).
            migrationBuilder.Sql(SQL_CREATE_BRANDS);
            migrationBuilder.Sql(SQL_LINK_CAMPAIGNS);
            migrationBuilder.Sql(SQL_INSTAGRAM_PROFILES);
            migrationBuilder.Sql(SQL_ENTRIES_USE_BRAND_PROFILE);
            // Research R5/R10: no logo is copied to the migrated brand (it starts without one) and
            // campaigns.logo_image is left untouched, so no public page gains or loses a logo.
        }

        private const string SQL_DEDUPLICATE_SLUGS = @"
UPDATE brands AS b
SET slug = LEFT(b.slug, 240) || '-' || b.brand_id
FROM (
    SELECT brand_id, ROW_NUMBER() OVER (PARTITION BY user_id, slug ORDER BY brand_id) AS rn
    FROM brands
) AS d
WHERE d.brand_id = b.brand_id AND d.rn > 1;";

        /// <summary>
        /// 1. One brand per user that has campaigns without brand and no brand at all: name = user name
        /// (fallback ""Minha marca""), slug from the name (same rules as SlugHelper: no accents, lower-case,
        /// [a-z0-9] joined by '-', up to 85 characters; fallback ""marca""), no logo (Research R5/R10:
        /// campaigns keep their own legacy logo).
        /// </summary>
        private const string SQL_CREATE_BRANDS = @"
INSERT INTO brands (user_id, name, slug, show_contact_email, created_at)
SELECT u.user_id,
       n.name,
       COALESCE(NULLIF(btrim(LEFT(btrim(regexp_replace(lower(translate(n.name,
           'áàâãäåçéèêëíìîïñóòôõöúùûüýÿÁÀÂÃÄÅÇÉÈÊËÍÌÎÏÑÓÒÔÕÖÚÙÛÜÝ',
           'aaaaaaceeeeiiiinooooouuuuyyaaaaaaceeeeiiiinooooouuuuy')), '[^a-z0-9]+', '-', 'g'), '-'), 85), '-'), ''), 'marca'),
       false,
       timezone('utc', now())
FROM users AS u
CROSS JOIN LATERAL (SELECT COALESCE(NULLIF(btrim(u.name), ''), 'Minha marca') AS name) AS n
WHERE EXISTS (SELECT 1 FROM campaigns AS c WHERE c.user_id = u.user_id AND c.brand_id IS NULL)
  AND NOT EXISTS (SELECT 1 FROM brands AS b WHERE b.user_id = u.user_id);";

        /// <summary>
        /// 3. Every campaign without brand goes to the brand of its owner (the oldest one when the owner
        /// already had brands before this migration), so 100% of the campaigns have a brand.
        /// </summary>
        private const string SQL_LINK_CAMPAIGNS = @"
UPDATE campaigns AS c
SET brand_id = (SELECT MIN(b.brand_id) FROM brands AS b WHERE b.user_id = c.user_id)
WHERE c.brand_id IS NULL
  AND EXISTS (SELECT 1 FROM brands AS b WHERE b.user_id = c.user_id);";

        /// <summary>
        /// 2. Instagram profile (network 1) of each brand without one = target of the most recent
        /// Instagram follow (2) / visit profile (52) entry of its campaigns (already normalized by feature 011).
        /// </summary>
        private const string SQL_INSTAGRAM_PROFILES = @"
INSERT INTO brand_profiles (brand_id, network, url, label, created_at)
SELECT DISTINCT ON (c.brand_id) c.brand_id, 1, ce.target_url, NULL, timezone('utc', now())
FROM campaign_entries AS ce
JOIN campaigns AS c ON c.campaign_id = ce.campaign_id
WHERE c.brand_id IS NOT NULL
  AND ce.entry_type IN (2, 52)
  AND ce.target_url IS NOT NULL AND btrim(ce.target_url) <> ''
  AND NOT EXISTS (SELECT 1 FROM brand_profiles AS bp WHERE bp.brand_id = c.brand_id AND bp.network = 1)
ORDER BY c.brand_id, ce.entry_id DESC;";

        /// <summary>
        /// 4. Entries 2/52 that point to exactly the brand Instagram profile now use the brand profile
        /// (target resolved on read); every other entry stays as it is (legacy, use_brand_profile = false).
        /// </summary>
        private const string SQL_ENTRIES_USE_BRAND_PROFILE = @"
UPDATE campaign_entries AS ce
SET use_brand_profile = true, target_url = NULL
FROM campaigns AS c, brand_profiles AS bp
WHERE ce.campaign_id = c.campaign_id
  AND bp.brand_id = c.brand_id
  AND bp.network = 1
  AND ce.entry_type IN (2, 52)
  AND ce.target_url = bp.url;";

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Entries converted by SQL_ENTRIES_USE_BRAND_PROFILE get their target back before the column
            // is dropped. Brands created by the Up (and campaigns.brand_id) are kept: they are valid
            // rows of the previous schema.
            migrationBuilder.Sql(@"
UPDATE campaign_entries AS ce
SET target_url = bp.url
FROM campaigns AS c, brand_profiles AS bp
WHERE ce.campaign_id = c.campaign_id
  AND bp.brand_id = c.brand_id
  AND bp.network = 1
  AND ce.use_brand_profile = true
  AND ce.target_url IS NULL
  AND ce.entry_type IN (2, 52);");

            migrationBuilder.DropTable(
                name: "brand_profiles");

            migrationBuilder.DropIndex(
                name: "ux_brands_user_slug",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "use_brand_profile",
                table: "campaign_entries");

            migrationBuilder.DropColumn(
                name: "contact_email",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "show_contact_email",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "brands");

            migrationBuilder.DropColumn(
                name: "website_url",
                table: "brands");

            migrationBuilder.CreateIndex(
                name: "IX_brands_user_id",
                table: "brands",
                column: "user_id");
        }
    }
}
