using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveIdempotencyKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_payment_idempotency_key",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment");

            migrationBuilder.DropColumn(
                name: "idempotency_key",
                schema: "billing",
                table: "payment");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment",
                sql: "payment_method IN ('CASH', 'BANK_TRANSFER', 'CARD', 'E_WALLET')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment");

            migrationBuilder.AddColumn<string>(
                name: "idempotency_key",
                schema: "billing",
                table: "payment",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_payment_idempotency_key",
                schema: "billing",
                table: "payment",
                column: "idempotency_key",
                unique: true,
                filter: "idempotency_key IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payment_method",
                schema: "billing",
                table: "payment",
                sql: "payment_method IN ('CASH', 'BANK_TRANSFER') OR (idempotency_key IS NULL AND payment_method IN ('CARD', 'E_WALLET'))");
        }
    }
}
