using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P06_MaterialsAllocation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "material_requirements",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                item_id = table.Column<Guid>(type: "uuid", nullable: true),
                location_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                unit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                stage = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reserved_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                issued_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                returned_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_material_requirements", x => x.id);
                table.ForeignKey(
                    name: "fk_material_requirements_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_material_requirements_locations_location_id",
                    column: x => x.location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_material_requirements_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "client_material_receipts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                material_requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                qty_received = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                received_by = table.Column<Guid>(type: "uuid", nullable: false),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                condition_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_client_material_receipts", x => x.id);
                table.ForeignKey(
                    name: "fk_client_material_receipts_material_requirements_material_req",
                    column: x => x.material_requirement_id,
                    principalTable: "material_requirements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_client_material_receipts_material_requirement_id",
            table: "client_material_receipts",
            column: "material_requirement_id");

        migrationBuilder.CreateIndex(
            name: "ix_material_requirements_item_id_location_id_source",
            table: "material_requirements",
            columns: new[] { "item_id", "location_id", "source" });

        migrationBuilder.CreateIndex(
            name: "ix_material_requirements_location_id",
            table: "material_requirements",
            column: "location_id");

        migrationBuilder.CreateIndex(
            name: "ix_material_requirements_order_id",
            table: "material_requirements",
            column: "order_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "client_material_receipts");

        migrationBuilder.DropTable(
            name: "material_requirements");
    }
}
