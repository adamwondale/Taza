using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P04_DesignAndGate1 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "approval_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                gate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                proof_id = table.Column<Guid>(type: "uuid", nullable: true),
                shared_channel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                shared_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                client_contact = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                evidence_file_id = table.Column<Guid>(type: "uuid", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_approval_logs", x => x.id);
                table.ForeignKey(
                    name: "fk_approval_logs_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "proofs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                file_ids = table.Column<string>(type: "jsonb", nullable: false),
                is_approved = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_proofs", x => x.id);
                table.ForeignKey(
                    name: "fk_proofs_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stored_files",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                original_name = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                mime_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                thumbnail_object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                order_id = table.Column<Guid>(type: "uuid", nullable: true),
                uploaded_by = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stored_files", x => x.id);
                table.ForeignKey(
                    name: "fk_stored_files_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "ix_approval_logs_order_id_at",
            table: "approval_logs",
            columns: new[] { "order_id", "at" });

        migrationBuilder.CreateIndex(
            name: "ix_proofs_order_id_version",
            table: "proofs",
            columns: new[] { "order_id", "version" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stored_files_object_key",
            table: "stored_files",
            column: "object_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stored_files_order_id",
            table: "stored_files",
            column: "order_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "approval_logs");

        migrationBuilder.DropTable(
            name: "proofs");

        migrationBuilder.DropTable(
            name: "stored_files");
    }
}
