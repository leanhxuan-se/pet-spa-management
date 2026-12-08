using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "transaction_reference",
                schema: "billing",
                table: "payment",
                type: "character varying",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying");

            // Dữ liệu cũ lưu giờ UTC thiếu thông tin múi giờ.
            migrationBuilder.Sql("""
                ALTER TABLE billing.payment
                    ALTER COLUMN paid_at TYPE timestamptz USING paid_at AT TIME ZONE 'UTC',
                    ALTER COLUMN paid_at DROP NOT NULL;
                UPDATE billing.payment
                    SET transaction_reference = NULL
                    WHERE transaction_reference ~ '^[[:space:]]*$';
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM billing.payment WHERE amount <> round(amount, 2)) THEN
                        RAISE EXCEPTION 'Billing upgrade would round historical payment amounts';
                    END IF;
                END
                $$;
                """);

            migrationBuilder.AlterColumn<decimal>(
                name: "amount",
                schema: "billing",
                table: "payment",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal");

            migrationBuilder.AddColumn<string>(
                name: "idempotency_key",
                schema: "billing",
                table: "payment",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "unit_price",
                schema: "billing",
                table: "invoice_item",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<decimal>(
                name: "amount",
                schema: "billing",
                table: "invoice_item",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<decimal>(
                name: "total_amount",
                schema: "billing",
                table: "invoice",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<decimal>(
                name: "subtotal",
                schema: "billing",
                table: "invoice",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<decimal>(
                name: "discount_amount",
                schema: "billing",
                table: "invoice",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<DateTime>(
                name: "paid_at",
                schema: "billing",
                table: "invoice",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE billing.invoice AS invoice
                SET paid_at = COALESCE(
                    (SELECT max(payment.paid_at) FROM billing.payment AS payment
                     WHERE payment.invoice_id = invoice.id AND payment.status = 'SUCCESS'),
                    invoice.finished_at)
                WHERE invoice.status = 'PAID';
                """);

            migrationBuilder.CreateIndex(
                name: "ux_payment_idempotency_key",
                schema: "billing",
                table: "payment",
                column: "idempotency_key",
                unique: true,
                filter: "idempotency_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_payment_transaction_reference",
                schema: "billing",
                table: "payment",
                column: "transaction_reference",
                unique: true,
                filter: "transaction_reference IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_amount",
                schema: "billing",
                table: "payment",
                sql: "amount > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment",
                sql: "payment_method IN ('CASH', 'BANK_TRANSFER') OR (idempotency_key IS NULL AND payment_method IN ('CARD', 'E_WALLET'))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_status",
                schema: "billing",
                table: "payment",
                sql: "status IN ('PENDING', 'SUCCESS', 'FAILED', 'REFUNDED')");

            migrationBuilder.CreateIndex(
                name: "IX_invoice_item_booking_details_id",
                schema: "billing",
                table: "invoice_item",
                column: "booking_details_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_item_amount",
                schema: "billing",
                table: "invoice_item",
                sql: "quantity > 0 AND unit_price >= 0 AND amount = quantity * unit_price");

            migrationBuilder.CreateIndex(
                name: "IX_invoice_booking_id",
                schema: "billing",
                table: "invoice",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_invoice_created_at",
                schema: "billing",
                table: "invoice",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_invoice_status",
                schema: "billing",
                table: "invoice",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_invoice_active_booking",
                schema: "billing",
                table: "invoice",
                column: "booking_id",
                unique: true,
                filter: "status <> 'CANCELLED'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_status",
                schema: "billing",
                table: "invoice",
                sql: "status IN ('DRAFT', 'UNPAID', 'PARTIALLY_PAID', 'PAID', 'CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_invoice_totals",
                schema: "billing",
                table: "invoice",
                sql: "discount_amount >= 0 AND discount_amount <= subtotal AND total_amount = subtotal - discount_amount");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM billing.invoice
                               WHERE subtotal <> trunc(subtotal) OR discount_amount <> trunc(discount_amount)
                                   OR total_amount <> trunc(total_amount))
                        OR EXISTS (SELECT 1 FROM billing.invoice_item
                                   WHERE unit_price <> trunc(unit_price) OR amount <> trunc(amount)) THEN
                        RAISE EXCEPTION 'Billing downgrade would round invoice amounts';
                    END IF;
                END
                $$;
                """);

            migrationBuilder.DropIndex(
                name: "ux_payment_idempotency_key",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropIndex(
                name: "ux_payment_transaction_reference",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_amount",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_status",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropIndex(
                name: "IX_invoice_item_booking_details_id",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_item_amount",
                schema: "billing",
                table: "invoice_item");

            migrationBuilder.DropIndex(
                name: "IX_invoice_booking_id",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropIndex(
                name: "IX_invoice_created_at",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropIndex(
                name: "IX_invoice_status",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropIndex(
                name: "ux_invoice_active_booking",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_status",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropCheckConstraint(
                name: "ck_invoice_totals",
                schema: "billing",
                table: "invoice");

            migrationBuilder.DropColumn(
                name: "idempotency_key",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropColumn(
                name: "paid_at",
                schema: "billing",
                table: "invoice");

            migrationBuilder.AlterColumn<string>(
                name: "transaction_reference",
                schema: "billing",
                table: "payment",
                type: "character varying",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying",
                oldNullable: true);

            migrationBuilder.Sql("""
                UPDATE billing.payment SET paid_at = '-infinity' WHERE paid_at IS NULL;
                ALTER TABLE billing.payment
                    ALTER COLUMN paid_at TYPE timestamp USING paid_at AT TIME ZONE 'UTC',
                    ALTER COLUMN paid_at SET NOT NULL;
                """);

            migrationBuilder.AlterColumn<decimal>(
                name: "amount",
                schema: "billing",
                table: "payment",
                type: "decimal",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<long>(
                name: "unit_price",
                schema: "billing",
                table: "invoice_item",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<long>(
                name: "amount",
                schema: "billing",
                table: "invoice_item",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<long>(
                name: "total_amount",
                schema: "billing",
                table: "invoice",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<long>(
                name: "subtotal",
                schema: "billing",
                table: "invoice",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<long>(
                name: "discount_amount",
                schema: "billing",
                table: "invoice",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);
        }
    }
}
