using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRedundantColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lịch cũ còn chờ đối soát bàn giao không chuyển tự động được sang mô hình mới.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM booking.booking WHERE legacy_handoff_needs_review) THEN
                        RAISE EXCEPTION 'Còn lịch có legacy_handoff_needs_review = true; cần đối soát trước khi chạy migration RemoveRedundantColumns.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AddColumn<DateTime>(
                name: "handed_off_at",
                schema: "booking",
                table: "booking_details",
                type: "timestamp with time zone",
                nullable: true);

            // Chuyển tập chi tiết đã bàn giao từ mảng trên lịch sang từng dòng.
            migrationBuilder.Sql("""
                UPDATE booking.booking_details AS d
                SET handed_off_at = b.sessions_created_at
                FROM booking.booking AS b
                WHERE d.booking_id = b.id AND d.id = ANY (b.handed_off_detail_ids);
                """);

            migrationBuilder.DropIndex(
                name: "IX_booking_details_id_booking_id",
                schema: "booking",
                table: "booking_details");

            migrationBuilder.DropCheckConstraint(
                name: "ck_booking_handoff",
                schema: "booking",
                table: "booking");

            migrationBuilder.DropCheckConstraint(
                name: "ck_booking_status",
                schema: "booking",
                table: "booking");

            // Trạng thái thanh toán chỉ còn ở hóa đơn; lịch đã thu tiền dừng ở COMPLETED.
            migrationBuilder.Sql("UPDATE booking.booking SET status = 'COMPLETED' WHERE status = 'PAID';");

            migrationBuilder.DropColumn(
                name: "handed_off_detail_ids",
                schema: "booking",
                table: "booking");

            migrationBuilder.DropColumn(
                name: "legacy_handoff_needs_review",
                schema: "booking",
                table: "booking");

            migrationBuilder.AddCheckConstraint(
                name: "ck_booking_status",
                schema: "booking",
                table: "booking",
                sql: "status IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'CANCELLED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_booking_status",
                schema: "booking",
                table: "booking");

            migrationBuilder.AddColumn<long[]>(
                name: "handed_off_detail_ids",
                schema: "booking",
                table: "booking",
                type: "bigint[]",
                nullable: true);

            // Dựng lại mảng chi tiết đã bàn giao. Không khôi phục được PAID: lịch đã thu tiền vẫn ở COMPLETED.
            migrationBuilder.Sql("""
                UPDATE booking.booking AS b
                SET handed_off_detail_ids = handed.ids
                FROM (SELECT booking_id, array_agg(id ORDER BY id) AS ids
                      FROM booking.booking_details
                      WHERE handed_off_at IS NOT NULL
                      GROUP BY booking_id) AS handed
                WHERE handed.booking_id = b.id AND b.sessions_created_at IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "handed_off_at",
                schema: "booking",
                table: "booking_details");

            migrationBuilder.AddColumn<bool>(
                name: "legacy_handoff_needs_review",
                schema: "booking",
                table: "booking",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_booking_details_id_booking_id",
                schema: "booking",
                table: "booking_details",
                columns: new[] { "id", "booking_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_booking_handoff",
                schema: "booking",
                table: "booking",
                sql: "(sessions_created_at IS NULL AND handed_off_detail_ids IS NULL) OR (sessions_created_at IS NOT NULL AND handed_off_detail_ids IS NOT NULL AND cardinality(handed_off_detail_ids) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_booking_status",
                schema: "booking",
                table: "booking",
                sql: "status IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'PAID', 'CANCELLED')");
        }
    }
}
