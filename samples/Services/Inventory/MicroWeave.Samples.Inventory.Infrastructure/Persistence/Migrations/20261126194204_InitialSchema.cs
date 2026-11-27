using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MicroWeave.Samples.Inventory.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "inventory_reservations",
            columns: table => new
            {
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                rejection = table.Column<string>(type: "jsonb", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inventory_reservations", x => x.order_id);
            });

        migrationBuilder.CreateTable(
            name: "product_stock",
            columns: table => new
            {
                product_id = table.Column<Guid>(type: "uuid", nullable: false),
                on_hand_quantity = table.Column<int>(type: "integer", nullable: false),
                reserved_quantity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_product_stock", x => x.product_id);
                table.CheckConstraint("ck_product_stock_quantities", "reserved_quantity >= 0 AND reserved_quantity <= on_hand_quantity");
            });

        migrationBuilder.CreateTable(
            name: "reservation_items",
            columns: table => new
            {
                product_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_reservation_items", x => new { x.order_id, x.product_id });
                table.CheckConstraint("ck_reservation_items_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "FK_reservation_items_inventory_reservations_order_id",
                    column: x => x.order_id,
                    principalTable: "inventory_reservations",
                    principalColumn: "order_id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "product_stock");

        migrationBuilder.DropTable(
            name: "reservation_items");

        migrationBuilder.DropTable(
            name: "inventory_reservations");
    }
}
