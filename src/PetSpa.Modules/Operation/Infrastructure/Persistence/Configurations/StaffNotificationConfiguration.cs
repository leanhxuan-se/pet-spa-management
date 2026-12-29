// Ánh xạ thông báo nội bộ của nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations;

// Ánh xạ bảng operation.staff_notification và các ràng buộc chống trùng lặp.
internal class StaffNotificationConfiguration : IEntityTypeConfiguration<StaffNotification>
{
    // Cấu hình bảng, cột, khóa ngoại và chỉ mục cho thông báo nội bộ.
    public void Configure(EntityTypeBuilder<StaffNotification> builder)
    {
        // 1. Cấu hình tên bảng và check constraint cho loại thông báo; đã đọc khi read_at có giá trị.
        builder.ToTable("staff_notification", table =>
        {
            table.HasCheckConstraint(
                "ck_staff_notification_type",
                "type IN ('ASSIGNED', 'REASSIGNED', 'REMINDER')");
        });

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("bigint")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.StaffAssignmentId)
            .HasColumnName("staff_assignment_id");

        builder.Property(x => x.Type)
            .HasColumnName("type")
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(x => x.Title)
            .HasColumnName("title")
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Message)
            .HasColumnName("message")
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(x => x.ReadAt)
            .HasColumnName("read_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

        // 4. Cấu hình quan hệ khóa ngoại và chỉ mục truy vấn.
        builder.HasOne(x => x.StaffAssignment)
            .WithMany()
            .HasForeignKey(x => x.StaffAssignmentId)
            .HasConstraintName("fk_staff_notification_staff_assignment")
            .OnDelete(DeleteBehavior.Restrict);

        // Đăng ký chỉ mục phục vụ tra cứu hoặc áp dụng tính duy nhất.
        builder.HasIndex(x => new { x.StaffAssignmentId, x.ReadAt });
    }
}
