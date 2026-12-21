using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P07_SamplesAndGate2 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "production_tickets",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                floor = table.Column<int>(type: "integer", nullable: false),
                target_qty = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                pause_reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                assigned_user_ids = table.Column<string>(type: "jsonb", nullable: false),
                photo_file_ids = table.Column<string>(type: "jsonb", nullable: false),
                notes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                revision = table.Column<int>(type: "integer", nullable: false),
                ready_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_production_tickets", x => x.id);
                table.ForeignKey(
                    name: "fk_production_tickets_order_lines_order_line_id",
                    column: x => x.order_line_id,
                    principalTable: "order_lines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_production_tickets_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_production_tickets_floor_status",
            table: "production_tickets",
            columns: new[] { "floor", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_production_tickets_order_id",
            table: "production_tickets",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_production_tickets_order_line_id",
            table: "production_tickets",
            column: "order_line_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "production_tickets");
    }
}
