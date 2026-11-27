using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MicroWeave.Samples.Orders.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddOrderWorkflow : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "order_workflows",
            columns: table => new
            {
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                next_action_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                timed_out_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancellation_started = table.Column<bool>(type: "boolean", nullable: false),
                compensation_attempts = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_order_workflows", x => x.order_id);
                table.ForeignKey(
                    name: "FK_order_workflows_orders_order_id",
                    column: x => x.order_id,
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_order_workflows_next_action_utc",
            table: "order_workflows",
            column: "next_action_utc",
            filter: "next_action_utc IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "order_workflows");
    }
}
