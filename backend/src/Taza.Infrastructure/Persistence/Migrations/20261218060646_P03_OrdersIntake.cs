using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P03_OrdersIntake : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "orders",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_no = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                client_id = table.Column<Guid>(type: "uuid", nullable: false),
                category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                specifications = table.Column<string>(type: "jsonb", nullable: false),
                deadline = table.Column<DateOnly>(type: "date", nullable: false),
                priority = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                previous_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                material_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                payment_terms = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                deposit_percent = table.Column<int>(type: "integer", nullable: false),
                deposit_gate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                payment_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                sample_required = table.Column<bool>(type: "boolean", nullable: false),
                design_revisions = table.Column<int>(type: "integer", nullable: false),
                sample_revisions = table.Column<int>(type: "integer", nullable: false),
                assigned_designer_id = table.Column<Guid>(type: "uuid", nullable: true),
                subtotal = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                discount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                total_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                row_version = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_orders", x => x.id);
                table.ForeignKey(
                    name: "fk_orders_clients_client_id",
                    column: x => x.client_id,
                    principalTable: "clients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "order_lines",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                description = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                unit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                size_breakdown = table.Column<string>(type: "jsonb", nullable: true),
                unit_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                line_total = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_order_lines_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "order_status_histories",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                to_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_status_histories", x => x.id);
                table.ForeignKey(
                    name: "fk_order_status_histories_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_order_lines_order_id_line_no",
            table: "order_lines",
            columns: new[] { "order_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_order_status_histories_order_id_at",
            table: "order_status_histories",
            columns: new[] { "order_id", "at" });

        migrationBuilder.CreateIndex(
            name: "ix_orders_client_id",
            table: "orders",
            column: "client_id");

        migrationBuilder.CreateIndex(
            name: "ix_orders_order_no",
            table: "orders",
            column: "order_no",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_orders_status_deadline",
            table: "orders",
            columns: new[] { "status", "deadline" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "order_lines");

        migrationBuilder.DropTable(
            name: "order_status_histories");

        migrationBuilder.DropTable(
            name: "orders");
    }
}
