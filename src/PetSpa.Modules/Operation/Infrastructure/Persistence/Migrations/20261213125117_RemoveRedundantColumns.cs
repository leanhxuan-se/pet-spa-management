using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRedundantColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_staff_shift_staff_id",
                schema: "operation",
                table: "staff_shift");

            migrationBuilder.DropIndex(
                name: "IX_staff_notification_staff_assignment_id_is_read_created_at",
                schema: "operation",
                table: "staff_notification");

            migrationBuilder.DropCheckConstraint(
                name: "ck_staff_notification_read_state",
                schema: "operation",
                table: "staff_notification");

            migrationBuilder.DropIndex(
                name: "IX_staff_assignment_service_session_id_is_active",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropIndex(
                name: "IX_staff_assignment_service_session_id_staff_id",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropIndex(
                name: "IX_staff_assignment_staff_id_is_active",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_staff_assignment_active_state",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropIndex(
                name: "IX_service_session_booking_id",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropColumn(
                name: "is_read",
                schema: "operation",
                table: "staff_notification");

            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.DropColumn(
                name: "booking_id",
                schema: "operation",
                table: "service_session");

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_staff_assignment_id_read_at",
                schema: "operation",
                table: "staff_notification",
                columns: new[] { "staff_assignment_id", "read_at" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_service_session_id_staff_id",
                schema: "operation",
                table: "staff_assignment",
                columns: new[] { "service_session_id", "staff_id" },
                unique: true,
                filter: "revoked_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_staff_notification_staff_assignment_id_read_at",
                schema: "operation",
                table: "staff_notification");

            migrationBuilder.DropIndex(
                name: "IX_staff_assignment_service_session_id_staff_id",
                schema: "operation",
                table: "staff_assignment");

            migrationBuilder.AddColumn<bool>(
                name: "is_read",
                schema: "operation",
                table: "staff_notification",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "operation",
                table: "staff_assignment",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<long>(
                name: "booking_id",
                schema: "operation",
                table: "service_session",
                type: "bigint",
                nullable: true);

            // Khôi phục cờ từ mốc thời gian và mã lịch từ chi tiết lịch hẹn.
            migrationBuilder.Sql("""
                UPDATE operation.staff_notification SET is_read = (read_at IS NOT NULL);
                UPDATE operation.staff_assignment SET is_active = (revoked_at IS NULL);
                UPDATE operation.service_session AS s
                SET booking_id = d.booking_id
                FROM booking.booking_details AS d
                WHERE d.id = s.booking_details_id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_staff_id",
                schema: "operation",
                table: "staff_shift",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_staff_assignment_id_is_read_created_at",
                schema: "operation",
                table: "staff_notification",
                columns: new[] { "staff_assignment_id", "is_read", "created_at" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_staff_notification_read_state",
                schema: "operation",
                table: "staff_notification",
                sql: "(is_read = FALSE AND read_at IS NULL) OR (is_read = TRUE AND read_at IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_service_session_id_is_active",
                schema: "operation",
                table: "staff_assignment",
                columns: new[] { "service_session_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_service_session_id_staff_id",
                schema: "operation",
                table: "staff_assignment",
                columns: new[] { "service_session_id", "staff_id" },
                unique: true,
                filter: "is_active = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_staff_id_is_active",
                schema: "operation",
                table: "staff_assignment",
                columns: new[] { "staff_id", "is_active" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_staff_assignment_active_state",
                schema: "operation",
                table: "staff_assignment",
                sql: "(is_active = TRUE AND revoked_at IS NULL) OR (is_active = FALSE AND revoked_at IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_service_session_booking_id",
                schema: "operation",
                table: "service_session",
                column: "booking_id");
        }
    }
}
