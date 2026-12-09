// Áp dụng hoặc hoàn tác thay đổi về thời điểm tạo, sửa và đăng nhập của tài khoản.
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetSpa.Modules.Auth.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountTimestamps : Migration
    {
        /// <summary>Áp dụng migration để cập nhật thời điểm tạo, sửa và đăng nhập của tài khoản.</summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Thêm thời điểm tạo và cập nhật với giá trị mặc định cho tài khoản cũ.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                schema: "petspa_auth",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            // Thêm thời điểm đăng nhập gần nhất, cho phép để trống.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_login_at",
                schema: "petspa_auth",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                schema: "petspa_auth",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");
        }

        /// <summary>Hoàn tác migration cho thời điểm tạo, sửa và đăng nhập của tài khoản.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Gỡ các cột thời gian đã thêm.
            migrationBuilder.DropColumn(
                name: "created_at",
                schema: "petspa_auth",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "last_login_at",
                schema: "petspa_auth",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "updated_at",
                schema: "petspa_auth",
                table: "accounts");
        }
    }
}
