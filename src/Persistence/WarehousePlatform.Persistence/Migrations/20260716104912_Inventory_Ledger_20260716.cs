using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WarehousePlatform.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inventory_Ledger_20260716 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "idempotency_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    operation = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    request_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    response_snapshot = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inventory_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    to_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    serial_id = table.Column<Guid>(type: "uuid", nullable: true),
                    movement_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status_from = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    status_to = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    reason_code_id = table.Column<Guid>(type: "uuid", nullable: true),
                    document_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    document_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reverses_transaction_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    posted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    posted_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_transactions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "lots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    manufacture_date = table.Column<DateOnly>(type: "date", nullable: true),
                    supplier_ref = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lots", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    serial_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    document_ref = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "serial_units",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    serial_number = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    current_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_serial_units", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "stock_balances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    serial_id = table.Column<Guid>(type: "uuid", nullable: true),
                    on_hand = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    available = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    reserved = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    blocked = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    quarantined = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_balances", x => x.id);
                    table.CheckConstraint("ck_stock_balances_non_negative", "on_hand >= 0 AND available >= 0 AND reserved >= 0 AND blocked >= 0 AND quarantined >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_idempotency_keys_organization_id_operation_key",
                table: "idempotency_keys",
                columns: new[] { "organization_id", "operation", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_document_type_document_id",
                table: "inventory_transactions",
                columns: new[] { "document_type", "document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_lot_id",
                table: "inventory_transactions",
                column: "lot_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_organization_id_item_id_occurred_at_~",
                table: "inventory_transactions",
                columns: new[] { "organization_id", "item_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_reverses_transaction_id",
                table: "inventory_transactions",
                column: "reverses_transaction_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_serial_id",
                table: "inventory_transactions",
                column: "serial_id");

            migrationBuilder.CreateIndex(
                name: "IX_lots_item_id_expiry_date",
                table: "lots",
                columns: new[] { "item_id", "expiry_date" });

            migrationBuilder.CreateIndex(
                name: "IX_lots_organization_id_item_id_lot_number",
                table: "lots",
                columns: new[] { "organization_id", "item_id", "lot_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reservations_organization_id_item_id_status",
                table: "reservations",
                columns: new[] { "organization_id", "item_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_serial_units_organization_id_item_id_serial_number",
                table: "serial_units",
                columns: new[] { "organization_id", "item_id", "serial_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_balances_organization_id_warehouse_id_item_id",
                table: "stock_balances",
                columns: new[] { "organization_id", "warehouse_id", "item_id" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_balances_organization_id_warehouse_id_item_id_locatio~",
                table: "stock_balances",
                columns: new[] { "organization_id", "warehouse_id", "item_id", "location_id", "lot_id", "serial_id" },
                unique: true);

            // Enforce ledger immutability at the database level (PostgreSQL). The application also
            // blocks UPDATE/DELETE in code; this trigger is the last line of defence. See ADR-0008.
            migrationBuilder.Sql(@"
                CREATE OR REPLACE FUNCTION prevent_inventory_ledger_mutation() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'inventory_transactions is append-only; correct stock with reversing movements';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_inventory_transactions_immutable
                BEFORE UPDATE OR DELETE ON inventory_transactions
                FOR EACH ROW EXECUTE FUNCTION prevent_inventory_ledger_mutation();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_inventory_transactions_immutable ON inventory_transactions;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS prevent_inventory_ledger_mutation();");

            migrationBuilder.DropTable(
                name: "idempotency_keys");

            migrationBuilder.DropTable(
                name: "inventory_transactions");

            migrationBuilder.DropTable(
                name: "lots");

            migrationBuilder.DropTable(
                name: "reservations");

            migrationBuilder.DropTable(
                name: "serial_units");

            migrationBuilder.DropTable(
                name: "stock_balances");
        }
    }
}
