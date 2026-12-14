using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Booking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceIncident : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_booking_details_status",
                schema: "booking",
                table: "booking_details");

            migrationBuilder.AddCheckConstraint(
                name: "ck_booking_details_status",
                schema: "booking",
                table: "booking_details",
                sql: "status IN ('ASSIGNED', 'WORKING', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_booking_details_status",
                schema: "booking",
                table: "booking_details");

            // Quay về trước D-24: dòng dừng vì sự cố trở thành dòng đã hủy.
            migrationBuilder.Sql("UPDATE booking.booking_details SET status = 'CANCELLED' WHERE status = 'INTERRUPTED';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_booking_details_status",
                schema: "booking",
                table: "booking_details",
                sql: "status IN ('ASSIGNED', 'WORKING', 'COMPLETED', 'CANCELLED')");
        }
    }
}
