using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P05_Inventory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "damage_requests",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                location_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                photo_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                decision_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                movement_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_damage_requests", x => x.id);
                table.ForeignKey(
                    name: "fk_damage_requests_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_damage_requests_locations_location_id",
                    column: x => x.location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                entity_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_read = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "stock_counts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                location_id = table.Column<Guid>(type: "uuid", nullable: false),
                counted_by = table.Column<Guid>(type: "uuid", nullable: false),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_counts", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_counts_locations_location_id",
                    column: x => x.location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_movements",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                location_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                unit_cost = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                order_id = table.Column<Guid>(type: "uuid", nullable: true),
                reference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                movement_date = table.Column<DateOnly>(type: "date", nullable: true),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_movements", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_movements_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_movements_locations_location_id",
                    column: x => x.location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_movements_suppliers_supplier_id",
                    column: x => x.supplier_id,
                    principalTable: "suppliers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_transfers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                to_location_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                out_movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                in_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                received_by = table.Column<Guid>(type: "uuid", nullable: true),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_transfers", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_transfers_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_transfers_locations_from_location_id",
                    column: x => x.from_location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_transfers_locations_to_location_id",
                    column: x => x.to_location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_count_lines",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                stock_count_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                system_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                counted_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                variance = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                adjustment_movement_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_count_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_count_lines_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_count_lines_stock_counts_stock_count_id",
                    column: x => x.stock_count_id,
                    principalTable: "stock_counts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_damage_requests_item_id",
            table: "damage_requests",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_damage_requests_location_id",
            table: "damage_requests",
            column: "location_id");

        migrationBuilder.CreateIndex(
            name: "ix_damage_requests_status_requested_at",
            table: "damage_requests",
            columns: new[] { "status", "requested_at" });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_id_is_read_created_at",
            table: "notifications",
            columns: new[] { "user_id", "is_read", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_count_lines_item_id",
            table: "stock_count_lines",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_count_lines_stock_count_id_item_id",
            table: "stock_count_lines",
            columns: new[] { "stock_count_id", "item_id" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_counts_location_id_at",
            table: "stock_counts",
            columns: new[] { "location_id", "at" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_at",
            table: "stock_movements",
            column: "at");

        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_item_id_location_id_at",
            table: "stock_movements",
            columns: new[] { "item_id", "location_id", "at" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_location_id",
            table: "stock_movements",
            column: "location_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_supplier_id",
            table: "stock_movements",
            column: "supplier_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_transfers_from_location_id",
            table: "stock_transfers",
            column: "from_location_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_transfers_item_id",
            table: "stock_transfers",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_transfers_status_created_at",
            table: "stock_transfers",
            columns: new[] { "status", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_transfers_to_location_id",
            table: "stock_transfers",
            column: "to_location_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "damage_requests");

        migrationBuilder.DropTable(
            name: "notifications");

        migrationBuilder.DropTable(
            name: "stock_count_lines");

        migrationBuilder.DropTable(
            name: "stock_movements");

        migrationBuilder.DropTable(
            name: "stock_transfers");

        migrationBuilder.DropTable(
            name: "stock_counts");
    }
}
