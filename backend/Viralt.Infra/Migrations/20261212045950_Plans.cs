using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Viralt.Infra.Migrations
{
    /// <inheritdoc />
    public partial class Plans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cpf_cnpj",
                table: "users",
                type: "character varying(14)",
                maxLength: 14,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "gateway_customer_id",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plan_key",
                table: "users",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "free");

            migrationBuilder.AddColumn<DateTime>(
                name: "plan_renews_at",
                table: "users",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "payment_events",
                columns: table => new
                {
                    payment_event_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    gateway_event_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    @event = table.Column<string>(name: "event", type: "character varying(60)", maxLength: 60, nullable: false),
                    gateway_payment_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    received_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    processed_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    result = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("payment_events_pkey", x => x.payment_event_id);
                });

            migrationBuilder.CreateTable(
                name: "subscriptions",
                columns: table => new
                {
                    subscription_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    plan_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "monthly"),
                    value = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    payment_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    card_brand = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    card_last4 = table.Column<string>(type: "character(4)", fixedLength: true, maxLength: 4, nullable: true),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    gateway_subscription_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    current_period_start = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    current_period_end = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    next_due_date = table.Column<DateTime>(type: "date", nullable: true),
                    scheduled_plan_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cancel_at_period_end = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    overdue_since = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    overdue_notices = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    canceled_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ends_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("subscriptions_pkey", x => x.subscription_id);
                    table.ForeignKey(
                        name: "fk_user_subscription",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "user_saved_cards",
                columns: table => new
                {
                    saved_card_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    gateway_customer_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    token_encrypted = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    brand = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    last4 = table.Column<string>(type: "character(4)", fixedLength: true, maxLength: 4, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("user_saved_cards_pkey", x => x.saved_card_id);
                    table.ForeignKey(
                        name: "fk_user_saved_card",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "orders",
                columns: table => new
                {
                    order_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<long>(type: "bigint", nullable: false),
                    subscription_id = table.Column<long>(type: "bigint", nullable: true),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    plan_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    list_amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    proration_credit = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    amount = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    payment_method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    payment_status = table.Column<short>(type: "smallint", nullable: false),
                    gateway_payment_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    card_brand = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    card_last4 = table.Column<string>(type: "character(4)", fixedLength: true, maxLength: 4, nullable: true),
                    paid_with_saved_card = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    saved_card_on_order = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    due_date = table.Column<DateTime>(type: "date", nullable: true),
                    pix_payload = table.Column<string>(type: "text", nullable: true),
                    pix_qr_image = table.Column<string>(type: "text", nullable: true),
                    boleto_digitable_line = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    paid_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    applied_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    apply_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    status_checked_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("orders_pkey", x => x.order_id);
                    table.ForeignKey(
                        name: "fk_subscription_order",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "subscription_id");
                    table.ForeignKey(
                        name: "fk_user_order",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_apply_at_pending",
                table: "orders",
                column: "apply_at",
                filter: "apply_at IS NOT NULL AND applied_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_subscription_id",
                table: "orders",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_user_created",
                table: "orders",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_orders_gateway_payment_id",
                table: "orders",
                column: "gateway_payment_id",
                unique: true,
                filter: "gateway_payment_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_orders_user_kind_pending",
                table: "orders",
                columns: new[] { "user_id", "kind" },
                unique: true,
                filter: "payment_status = 2");

            migrationBuilder.CreateIndex(
                name: "ix_payment_events_gateway_payment_id",
                table: "payment_events",
                column: "gateway_payment_id");

            migrationBuilder.CreateIndex(
                name: "ux_payment_events_gateway_event_id",
                table: "payment_events",
                column: "gateway_event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_subscriptions_gateway_subscription_id",
                table: "subscriptions",
                column: "gateway_subscription_id",
                unique: true,
                filter: "gateway_subscription_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_subscriptions_user_in_force",
                table: "subscriptions",
                column: "user_id",
                unique: true,
                filter: "status IN (2, 3)");

            migrationBuilder.CreateIndex(
                name: "ux_user_saved_cards_user_id",
                table: "user_saved_cards",
                column: "user_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "orders");

            migrationBuilder.DropTable(
                name: "payment_events");

            migrationBuilder.DropTable(
                name: "user_saved_cards");

            migrationBuilder.DropTable(
                name: "subscriptions");

            migrationBuilder.DropColumn(
                name: "cpf_cnpj",
                table: "users");

            migrationBuilder.DropColumn(
                name: "gateway_customer_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "plan_key",
                table: "users");

            migrationBuilder.DropColumn(
                name: "plan_renews_at",
                table: "users");
        }
    }
}
