using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRedundantColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_item_amount",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.DropColumn(
                name: "amount",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.DropColumn(
                name: "quantity",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.DropColumn(
                name: "finished_at",
                schema: "billing",
                table: "invoice");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_item_unit_price",
                schema: "billing",
                table: "invoice_item",
                sql: "unit_price >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_item_unit_price",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.AddColumn<decimal>(
                name: "amount",
                schema: "billing",
                table: "invoice_item",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "quantity",
                schema: "billing",
                table: "invoice_item",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "finished_at",
                schema: "billing",
                table: "invoice",
                type: "timestamp with time zone",
                nullable: true);

            // Mỗi dòng hóa đơn tương ứng một dịch vụ: số lượng 1, thành tiền bằng đơn giá.
            migrationBuilder.Sql("""
                UPDATE billing.invoice_item SET quantity = 1, amount = unit_price;
                UPDATE billing.invoice SET finished_at = created_at;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_item_amount",
                schema: "billing",
                table: "invoice_item",
                sql: "quantity > 0 AND unit_price >= 0 AND amount = quantity * unit_price");
        }
    }
}
