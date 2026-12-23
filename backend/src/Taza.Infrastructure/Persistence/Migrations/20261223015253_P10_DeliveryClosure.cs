using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P10_DeliveryClosure : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "deliveries",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                receiver_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                receiver_phone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                delivered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                photo_id = table.Column<Guid>(type: "uuid", nullable: true),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_deliveries", x => x.id);
                table.ForeignKey(
                    name: "fk_deliveries_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_deliveries_stored_files_photo_id",
                    column: x => x.photo_id,
                    principalTable: "stored_files",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "delivery_lines",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_delivery_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_delivery_lines_deliveries_delivery_id",
                    column: x => x.delivery_id,
                    principalTable: "deliveries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_delivery_lines_order_lines_order_line_id",
                    column: x => x.order_line_id,
                    principalTable: "order_lines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_deliveries_order_id_delivered_at",
            table: "deliveries",
            columns: new[] { "order_id", "delivered_at" });

        migrationBuilder.CreateIndex(
            name: "ix_deliveries_photo_id",
            table: "deliveries",
            column: "photo_id");

        migrationBuilder.CreateIndex(
            name: "ix_delivery_lines_delivery_id_order_line_id",
            table: "delivery_lines",
            columns: new[] { "delivery_id", "order_line_id" });

        migrationBuilder.CreateIndex(
            name: "ix_delivery_lines_order_line_id",
            table: "delivery_lines",
            column: "order_line_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "delivery_lines");

        migrationBuilder.DropTable(
            name: "deliveries");
    }
}
