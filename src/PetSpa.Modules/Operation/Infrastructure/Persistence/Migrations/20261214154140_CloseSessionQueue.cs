using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CloseSessionQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "queue_closed_at",
                schema: "operation",
                table: "service_session",
                type: "timestamp with time zone",
                nullable: true);

            // Đóng một lần các nhóm đã xong để lần hỏi đầu tiên không phải xử lý cả lịch sử (D-25):
            // lịch đã hủy, lịch COMPLETED không có dòng hoàn thành, lịch có hóa đơn PAID.
            // Lịch có hóa đơn UNPAID vẫn mở để quay lại hàng chờ nếu hóa đơn bị hủy.
            migrationBuilder.Sql("""
                DO $migration$
                BEGIN
                    IF to_regclass('booking.booking') IS NOT NULL AND to_regclass('booking.booking_details') IS NOT NULL THEN
                        UPDATE operation.service_session AS session
                        SET queue_closed_at = now()
                        FROM booking.booking_details AS detail
                        JOIN booking.booking AS reservation ON reservation.id = detail.booking_id
                        WHERE session.booking_details_id = detail.id
                            AND session.queue_closed_at IS NULL
                            AND (reservation.status IN ('CANCELLED', 'PAID')
                                OR (reservation.status = 'COMPLETED' AND NOT EXISTS (
                                    SELECT 1 FROM booking.booking_details AS done
                                    WHERE done.booking_id = reservation.id AND done.status = 'COMPLETED')));

                        IF to_regclass('billing.invoice') IS NOT NULL THEN
                            UPDATE operation.service_session AS session
                            SET queue_closed_at = now()
                            FROM booking.booking_details AS detail
                            JOIN billing.invoice AS invoice ON invoice.booking_id = detail.booking_id AND invoice.status = 'PAID'
                            WHERE session.booking_details_id = detail.id
                                AND session.queue_closed_at IS NULL;
                        END IF;
                    END IF;
                END;
                $migration$;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_service_session_open_queue",
                schema: "operation",
                table: "service_session",
                column: "booking_details_id",
                filter: "queue_closed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_service_session_open_queue",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropColumn(
                name: "queue_closed_at",
                schema: "operation",
                table: "service_session");
        }
    }
}
