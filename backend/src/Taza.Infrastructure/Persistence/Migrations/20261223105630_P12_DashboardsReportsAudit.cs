using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P12_DashboardsReportsAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "audit_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                entity_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                entity_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                old_values_json = table.Column<string>(type: "jsonb", nullable: true),
                new_values_json = table.Column<string>(type: "jsonb", nullable: true),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_logs", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "order_links",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                linked_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_links", x => x.id);
                table.ForeignKey(
                    name: "fk_order_links_orders_linked_order_id",
                    column: x => x.linked_order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_order_links_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_at",
            table: "audit_logs",
            column: "at",
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_entity_name_entity_id",
            table: "audit_logs",
            columns: new[] { "entity_name", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_logs_user_id_at",
            table: "audit_logs",
            columns: new[] { "user_id", "at" });

        migrationBuilder.CreateIndex(
            name: "ix_order_links_linked_order_id",
            table: "order_links",
            column: "linked_order_id");

        migrationBuilder.CreateIndex(
            name: "ix_order_links_order_id_linked_order_id",
            table: "order_links",
            columns: new[] { "order_id", "linked_order_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_logs");

        migrationBuilder.DropTable(
            name: "order_links");
    }
}
