// Tạo hoặc hoàn tác schema vận hành với phòng, nhân viên, ca, phiên, phân công và thông báo.
using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialOperation : Migration
    {
        /// <summary>Áp dụng migration để tạo schema vận hành với phòng, nhân viên, ca, phiên, phân công và thông báo.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tạo schema của module nếu cần.
            migrationBuilder.EnsureSchema(
                name: "operation");

            // Tạo các bảng, khóa chính và quan hệ theo thứ tự phụ thuộc.
            migrationBuilder.CreateTable(
                name: "room",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    room_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    room_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "AVAILABLE"),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room", x => x.id);
                    table.CheckConstraint("ck_room_status", "status IN ('AVAILABLE', 'UNAVAILABLE', 'MAINTENANCE')");
                });

            migrationBuilder.CreateTable(
                name: "staff",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    fullname = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    position = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    hired_date = table.Column<DateOnly>(type: "date", nullable: true),
                    avatar_url = table.Column<string>(type: "text", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "ACTIVE"),
                    access_stamp = table.Column<Guid>(type: "uuid", nullable: false, defaultValue: new Guid("00000000-0000-0000-0000-000000000000")),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff", x => x.id);
                    table.CheckConstraint("ck_staff_gender", "gender IN ('MALE', 'FEMALE', 'OTHER')");
                    table.CheckConstraint("ck_staff_role", "role IN ('MANAGER', 'RECEPTIONIST', 'STAFF', 'ADMIN')");
                    table.CheckConstraint("ck_staff_status", "status IN ('ACTIVE', 'INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "service_session",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    booking_details_id = table.Column<long>(type: "bigint", nullable: false),
                    room_id = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "WAITING"),
                    expected_start_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expected_finish_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_session", x => x.id);
                    table.CheckConstraint("ck_service_session_actual_time_order", "started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at");
                    table.CheckConstraint("ck_service_session_expected_time_order", "expected_start_at IS NULL OR expected_finish_at IS NULL OR expected_finish_at >= expected_start_at");
                    table.CheckConstraint("ck_service_session_status", "status IN ('WAITING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "fk_service_session_room",
                        column: x => x.room_id,
                        principalSchema: "operation",
                        principalTable: "room",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_shift",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<long>(type: "bigint", nullable: false),
                    shift_date = table.Column<DateOnly>(type: "date", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "SCHEDULED"),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    finished_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_shift", x => x.id);
                    table.CheckConstraint("ck_staff_shift_actual_time_order", "started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at");
                    table.CheckConstraint("ck_staff_shift_status", "status IN ('SCHEDULED', 'WORKING', 'COMPLETED', 'CANCELLED')");
                    table.CheckConstraint("ck_staff_shift_time_order", "end_time > start_time");
                    table.ForeignKey(
                        name: "fk_staff_shift_staff",
                        column: x => x.staff_id,
                        principalSchema: "operation",
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_assignment",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    service_session_id = table.Column<long>(type: "bigint", nullable: false),
                    staff_id = table.Column<long>(type: "bigint", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    assigned_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    replaced_by_assignment_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_assignment", x => x.id);
                    table.CheckConstraint("ck_staff_assignment_active_state", "(is_active = TRUE AND revoked_at IS NULL) OR (is_active = FALSE AND revoked_at IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_staff_assignment_service_session",
                        column: x => x.service_session_id,
                        principalSchema: "operation",
                        principalTable: "service_session",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_assignment_staff",
                        column: x => x.staff_id,
                        principalSchema: "operation",
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_notification",
                schema: "operation",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<long>(type: "bigint", nullable: false),
                    service_session_id = table.Column<long>(type: "bigint", nullable: false),
                    staff_assignment_id = table.Column<long>(type: "bigint", nullable: false),
                    type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    is_read = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    read_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_notification", x => x.id);
                    table.CheckConstraint("ck_staff_notification_read_state", "(is_read = FALSE AND read_at IS NULL) OR (is_read = TRUE AND read_at IS NOT NULL)");
                    table.CheckConstraint("ck_staff_notification_type", "type IN ('ASSIGNED', 'REASSIGNED', 'REMINDER')");
                    table.ForeignKey(
                        name: "fk_staff_notification_service_session",
                        column: x => x.service_session_id,
                        principalSchema: "operation",
                        principalTable: "service_session",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_notification_staff",
                        column: x => x.staff_id,
                        principalSchema: "operation",
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_notification_staff_assignment",
                        column: x => x.staff_assignment_id,
                        principalSchema: "operation",
                        principalTable: "staff_assignment",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Tạo các chỉ mục để tra cứu và áp dụng ràng buộc duy nhất.
            migrationBuilder.CreateIndex(
                name: "IX_room_room_name",
                schema: "operation",
                table: "room",
                column: "room_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_session_booking_details_id",
                schema: "operation",
                table: "service_session",
                column: "booking_details_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_session_room_id",
                schema: "operation",
                table: "service_session",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_service_session_status",
                schema: "operation",
                table: "service_session",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_staff_email",
                schema: "operation",
                table: "staff",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_phone",
                schema: "operation",
                table: "staff",
                column: "phone",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_service_session_id",
                schema: "operation",
                table: "staff_assignment",
                column: "service_session_id");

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
                name: "IX_staff_assignment_staff_id",
                schema: "operation",
                table: "staff_assignment",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignment_staff_id_is_active",
                schema: "operation",
                table: "staff_assignment",
                columns: new[] { "staff_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_idempotency_key",
                schema: "operation",
                table: "staff_notification",
                column: "idempotency_key",
                unique: true,
                filter: "idempotency_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_service_session_id",
                schema: "operation",
                table: "staff_notification",
                column: "service_session_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_staff_assignment_id",
                schema: "operation",
                table: "staff_notification",
                column: "staff_assignment_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_notification_staff_id_is_read_created_at",
                schema: "operation",
                table: "staff_notification",
                columns: new[] { "staff_id", "is_read", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_shift_date",
                schema: "operation",
                table: "staff_shift",
                column: "shift_date");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_staff_id",
                schema: "operation",
                table: "staff_shift",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_staff_id_shift_date",
                schema: "operation",
                table: "staff_shift",
                columns: new[] { "staff_id", "shift_date" });
        }

        /// <summary>Hoàn tác migration cho schema vận hành với phòng, nhân viên, ca, phiên, phân công và thông báo.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Gỡ các bảng phụ thuộc trước các bảng được tham chiếu.
            migrationBuilder.DropTable(
                name: "staff_notification",
                schema: "operation");

            migrationBuilder.DropTable(
                name: "staff_shift",
                schema: "operation");

            migrationBuilder.DropTable(
                name: "staff_assignment",
                schema: "operation");

            migrationBuilder.DropTable(
                name: "service_session",
                schema: "operation");

            migrationBuilder.DropTable(
                name: "staff",
                schema: "operation");

            migrationBuilder.DropTable(
                name: "room",
                schema: "operation");
        }
    }
}
