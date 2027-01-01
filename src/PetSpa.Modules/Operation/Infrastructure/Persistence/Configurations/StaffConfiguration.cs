// Ánh xạ nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations;

internal class StaffConfiguration : IEntityTypeConfiguration<Staff>
{
    // Cấu hình bảng, cột và các ràng buộc cho nhân viên.
    public void Configure(EntityTypeBuilder<Staff> builder)
    {
        // 1. Cấu hình tên bảng và các ràng buộc.
        builder.ToTable("staff", table =>
        {
            table.HasCheckConstraint("ck_staff_gender", "gender IN ('MALE', 'FEMALE', 'OTHER')");
            table.HasCheckConstraint("ck_staff_role", "role IN ('MANAGER', 'RECEPTIONIST', 'STAFF', 'ADMIN')");
            table.HasCheckConstraint("ck_staff_status", "status IN ('ACTIVE', 'INACTIVE')");
        });

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("bigint")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.FullName)
            .HasColumnName("fullname")
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(x => x.Gender)
            .HasColumnName("gender")
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.DateOfBirth)
            .HasColumnName("date_of_birth")
            .HasColumnType("date");

        builder.Property(x => x.Email)
            .HasColumnName("email")
            .IsRequired()
            .HasMaxLength(255);
        // 4. Cấu hình quan hệ hoặc chỉ mục.
        builder.HasIndex(x => x.Email).IsUnique();

        builder.Property(x => x.Phone)
            .HasColumnName("phone")
            .IsRequired()
            .HasMaxLength(30);
        builder.HasIndex(x => x.Phone).IsUnique();

        builder.Property(x => x.Position)
            .HasColumnName("position")
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(x => x.HiredDate)
            .HasColumnName("hired_date")
            .HasColumnType("date");

        builder.Property(x => x.AvatarUrl)
            .HasColumnName("avatar_url")
            .HasColumnType("text");

        builder.Property(x => x.Note)
            .HasColumnName("note")
            .HasColumnType("text");

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasDefaultValue(StaffStatus.ACTIVE)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

        builder.Property(x => x.AccessStamp).HasColumnName("access_stamp").HasDefaultValue(Guid.Empty);

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

    }
}
