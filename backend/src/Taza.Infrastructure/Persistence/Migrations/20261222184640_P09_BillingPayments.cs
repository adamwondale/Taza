using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P09_BillingPayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "credit_authorizations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                authorized_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                authorized_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credit_authorizations", x => x.id);
                table.ForeignKey(
                    name: "fk_credit_authorizations_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoices",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                vat_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                withholding_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                fiscal_receipt_no = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoices", x => x.id);
                table.ForeignKey(
                    name: "fk_invoices_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                bank_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                cheque_no = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                attachment_id = table.Column<Guid>(type: "uuid", nullable: true),
                reversal_of_payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payments", x => x.id);
                table.ForeignKey(
                    name: "fk_payments_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_payments_payments_reversal_of_payment_id",
                    column: x => x.reversal_of_payment_id,
                    principalTable: "payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "cheque_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cheque_events", x => x.id);
                table.ForeignKey(
                    name: "fk_cheque_events_payments_payment_id",
                    column: x => x.payment_id,
                    principalTable: "payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "refund_decisions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                refund_payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                decided_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_refund_decisions", x => x.id);
                table.ForeignKey(
                    name: "fk_refund_decisions_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_refund_decisions_payments_refund_payment_id",
                    column: x => x.refund_payment_id,
                    principalTable: "payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_cheque_events_payment_id_recorded_at",
            table: "cheque_events",
            columns: new[] { "payment_id", "recorded_at" });

        migrationBuilder.CreateIndex(
            name: "ix_credit_authorizations_order_id",
            table: "credit_authorizations",
            column: "order_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_invoices_order_id_final_unique",
            table: "invoices",
            column: "order_id",
            unique: true,
            filter: "type = 'Final'");

        migrationBuilder.CreateIndex(
            name: "ix_payments_order_id_created_at",
            table: "payments",
            columns: new[] { "order_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_payments_reversal_of_payment_id",
            table: "payments",
            column: "reversal_of_payment_id");

        migrationBuilder.CreateIndex(
            name: "ix_refund_decisions_order_id",
            table: "refund_decisions",
            column: "order_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_refund_decisions_refund_payment_id",
            table: "refund_decisions",
            column: "refund_payment_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "cheque_events");

        migrationBuilder.DropTable(
            name: "credit_authorizations");

        migrationBuilder.DropTable(
            name: "invoices");

        migrationBuilder.DropTable(
            name: "refund_decisions");

        migrationBuilder.DropTable(
            name: "payments");
    }
}
