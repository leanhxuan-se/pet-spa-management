// Thêm hoặc bỏ cột tài khoản giao và thu hồi phân công.
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignmentActors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "assigned_by_account_id",
                schema: "operation",
                table: "staff_assignment",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "revoked_by_account_id",
                schema: "operation",
                table: "staff_assignment",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "assigned_by_account_id",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropColumn(
                name: "revoked_by_account_id",
                schema: "operation",
                table: "staff_assignment");
        }
    }
}
