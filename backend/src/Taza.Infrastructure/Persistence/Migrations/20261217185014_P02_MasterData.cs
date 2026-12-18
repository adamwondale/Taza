using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Taza.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class P02_MasterData : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "clients",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                contact_person = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                phones = table.Column<List<string>>(type: "text[]", nullable: false),
                normalized_phones = table.Column<List<string>>(type: "text[]", nullable: false),
                phones_search = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                telegram = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                whats_app = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                address = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                tin = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                credit_limit = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clients", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "items",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                name_en = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                name_am = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                unit = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                standard_cost = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                active = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_items", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "locations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                name_en = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                name_am = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                floor = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_locations", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "suppliers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                items_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_suppliers", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "item_locations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                location_id = table.Column<Guid>(type: "uuid", nullable: false),
                reorder_level = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                on_hand = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false),
                reserved = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_item_locations", x => x.id);
                table.ForeignKey(
                    name: "fk_item_locations_items_item_id",
                    column: x => x.item_id,
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_item_locations_locations_location_id",
                    column: x => x.location_id,
                    principalTable: "locations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_clients_name",
            table: "clients",
            column: "name");

        migrationBuilder.CreateIndex(
            name: "ix_clients_tin",
            table: "clients",
            column: "tin");

        migrationBuilder.CreateIndex(
            name: "ix_item_locations_item_id_location_id",
            table: "item_locations",
            columns: new[] { "item_id", "location_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_item_locations_location_id",
            table: "item_locations",
            column: "location_id");

        migrationBuilder.CreateIndex(
            name: "ix_items_code",
            table: "items",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_locations_code",
            table: "locations",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_suppliers_name",
            table: "suppliers",
            column: "name");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clients");

        migrationBuilder.DropTable(
            name: "item_locations");

        migrationBuilder.DropTable(
            name: "suppliers");

        migrationBuilder.DropTable(
            name: "items");

        migrationBuilder.DropTable(
            name: "locations");
    }
}
