using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceIncident : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_service_session_status",
                schema: "operation",
                table: "service_session");

            migrationBuilder.AddColumn<string>(
                name: "incident_reason",
                schema: "operation",
                table: "service_session",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "interrupted_at",
                schema: "operation",
                table: "service_session",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "interrupted_by_account_id",
                schema: "operation",
                table: "service_session",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_service_session_incident",
                schema: "operation",
                table: "service_session",
                sql: "(status = 'INTERRUPTED') = (incident_reason IS NOT NULL AND interrupted_at IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_service_session_status",
                schema: "operation",
                table: "service_session",
                sql: "status IN ('WAITING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_service_session_incident",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_service_session_status",
                schema: "operation",
                table: "service_session");

            // Quay về trước D-24: phiên dừng vì sự cố trở thành phiên đã hủy (mất lý do sự cố).
            migrationBuilder.Sql("UPDATE operation.service_session SET status = 'CANCELLED' WHERE status = 'INTERRUPTED';");

            migrationBuilder.DropColumn(
                name: "incident_reason",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropColumn(
                name: "interrupted_at",
                schema: "operation",
                table: "service_session");

            migrationBuilder.DropColumn(
                name: "interrupted_by_account_id",
                schema: "operation",
                table: "service_session");

            migrationBuilder.AddCheckConstraint(
                name: "ck_service_session_status",
                schema: "operation",
                table: "service_session",
                sql: "status IN ('WAITING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED')");
        }
    }
}
