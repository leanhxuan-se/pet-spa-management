// Áp dụng hoặc hoàn tác thay đổi về mã lịch hẹn trên phiên dịch vụ và dữ liệu liên kết từ các chi tiết cũ.
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkServiceSessionsToBookings : Migration
    {
        /// <summary>Áp dụng migration để cập nhật mã lịch hẹn trên phiên dịch vụ và dữ liệu liên kết từ các chi tiết cũ.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Thêm mã lịch hẹn có thể để trống trên phiên dịch vụ.
            migrationBuilder.AddColumn<long>(
                name: "booking_id",
                schema: "operation",
                table: "service_session",
                type: "bigint",
                nullable: true);

            // Điền mã lịch từ chi tiết bàn giao cũ nếu bảng chi tiết đã tồn tại.
            migrationBuilder.Sql("""
                DO $migration$
                BEGIN
                    IF to_regclass('booking.booking_details') IS NOT NULL THEN
                        UPDATE operation.service_session AS session
                        SET booking_id = detail.booking_id
                        FROM booking.booking_details AS detail
                        WHERE session.booking_details_id = detail.id;
                    END IF;
                END;
                $migration$;
                """);

            // Tạo chỉ mục để đọc các phiên theo mã lịch.
            migrationBuilder.CreateIndex(
                name: "IX_service_session_booking_id",
                schema: "operation",
                table: "service_session",
                column: "booking_id");
        }

        /// <summary>Hoàn tác migration cho mã lịch hẹn trên phiên dịch vụ và dữ liệu liên kết từ các chi tiết cũ.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Gỡ chỉ mục trước khi xóa cột mã lịch.
            migrationBuilder.DropIndex(
                name: "IX_service_session_booking_id",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropColumn(
                name: "booking_id",
                schema: "operation",
                table: "service_session");
        }
    }
}
