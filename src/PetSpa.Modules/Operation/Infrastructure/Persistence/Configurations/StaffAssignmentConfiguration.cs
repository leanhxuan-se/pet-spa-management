// Ánh xạ phân công nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations;

internal class StaffAssignmentConfiguration : IEntityTypeConfiguration<StaffAssignment>
{
    // Cấu hình bảng, cột và các ràng buộc cho phân công nhân viên.
    public void Configure(EntityTypeBuilder<StaffAssignment> builder)
    {
        // 1. Cấu hình tên bảng; phân công còn hiệu lực khi revoked_at IS NULL.
        builder.ToTable("staff_assignment");

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("bigint")
            .UseIdentityByDefaultColumn();

        // Chỉ ngăn trùng lặp giữa các phân công còn hiệu lực; giữ lại lịch sử nhân viên cũ nếu đổi người rồi giao lại.
        builder.HasIndex(x => new { x.ServiceSessionId, x.StaffId })
            .IsUnique()
            .HasFilter("revoked_at IS NULL");

        // 4. Cấu hình quan hệ và chỉ mục theo khóa ngoại.
        builder.HasIndex(x => x.ServiceSessionId);
        builder.HasIndex(x => x.StaffId);

        builder.Property(x => x.ServiceSessionId)
            .HasColumnName("service_session_id");

        // Khai báo quan hệ và khóa ngoại với các bảng liên quan.
        builder.HasOne(x => x.ServiceSession)
            .WithMany(y => y.StaffAssignments)
            .HasForeignKey(z => z.ServiceSessionId)
            .HasConstraintName("fk_staff_assignment_service_session")
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.StaffId)
            .HasColumnName("staff_id");

        builder.HasOne(x => x.Staff)
            .WithMany(y => y.StaffAssignments)
            .HasForeignKey(z => z.StaffId)
            .HasConstraintName("fk_staff_assignment_staff")
            .OnDelete(DeleteBehavior.Restrict);


        builder.Property(x => x.AssignedAt)
            .HasColumnName("assigned_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

        builder.Property(x => x.RevokedAt)
            .HasColumnName("revoked_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.AssignedByAccountId)
            .HasColumnName("assigned_by_account_id");

        builder.Property(x => x.RevokedByAccountId)
            .HasColumnName("revoked_by_account_id");

        builder.Property(x => x.ReplacedByAssignmentId)
            .HasColumnName("replaced_by_assignment_id")
            .HasColumnType("bigint");
    }
}
