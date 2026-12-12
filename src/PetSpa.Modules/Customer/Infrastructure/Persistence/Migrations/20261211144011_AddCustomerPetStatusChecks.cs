// Thêm CHECK cho trạng thái, loài và giới tính của khách hàng và thú cưng (D-14).
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Customer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerPetStatusChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_pet_gender",
                schema: "customer",
                table: "pet",
                sql: "gender IN ('MALE', 'FEMALE', 'OTHER')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pet_species",
                schema: "customer",
                table: "pet",
                sql: "species IN ('DOG', 'CAT', 'CHICKEN', 'FISH', 'OTHER')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pet_status",
                schema: "customer",
                table: "pet",
                sql: "status IN ('ACTIVE', 'INACTIVE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customer_gender",
                schema: "customer",
                table: "customer",
                sql: "gender IN ('MALE', 'FEMALE', 'OTHER')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customer_status",
                schema: "customer",
                table: "customer",
                sql: "status IN ('ACTIVE', 'INACTIVE')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pet_gender",
                schema: "customer",
                table: "pet");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pet_species",
                schema: "customer",
                table: "pet");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pet_status",
                schema: "customer",
                table: "pet");

            migrationBuilder.DropCheckConstraint(
                name: "ck_customer_gender",
                schema: "customer",
                table: "customer");

            migrationBuilder.DropCheckConstraint(
                name: "ck_customer_status",
                schema: "customer",
                table: "customer");
        }
    }
}
