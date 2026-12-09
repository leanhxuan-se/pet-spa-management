// Ánh xạ ca làm của nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations
{
    internal class StaffShiftConfiguration : IEntityTypeConfiguration<StaffShift>
    {
        // Cấu hình bảng, cột và các ràng buộc cho ca làm của nhân viên.
        public void Configure(EntityTypeBuilder<StaffShift> Builder)
        {
            // 1. Cấu hình tên bảng và các ràng buộc.
            Builder.ToTable("staff_shift", table =>
            {
                table.HasCheckConstraint("ck_staff_shift_status", "status IN ('SCHEDULED', 'WORKING', 'COMPLETED', 'CANCELLED')");
                table.HasCheckConstraint("ck_staff_shift_time_order", "end_time > start_time");
                table.HasCheckConstraint(
                    "ck_staff_shift_actual_time_order",
                    "started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at");
            });

            // 2. Cấu hình khóa chính.
            Builder.HasKey(x => x.Id);

            // 3. Cấu hình các cột và kiểu dữ liệu.
            Builder.Property(x => x.Id)
                .HasColumnName("id")
                .HasColumnType("bigint")
                .UseIdentityByDefaultColumn();

            // 4. Cấu hình quan hệ hoặc chỉ mục.
            Builder.HasIndex(x => x.StaffId);
            Builder.HasIndex(x => x.ShiftDate);
            Builder.HasIndex(x => new { x.StaffId, x.ShiftDate });

            Builder.Property(x => x.StaffId)
                .HasColumnName("staff_id");

            // Khai báo quan hệ và khóa ngoại với các bảng liên quan.
            Builder.HasOne(x => x.Staff)
                .WithMany(y => y.StaffShifts)
                .HasForeignKey(z => z.StaffId)
                .HasConstraintName("fk_staff_shift_staff")
                .OnDelete(DeleteBehavior.Restrict);

            Builder.Property(x => x.ShiftDate)
                .HasColumnName("shift_date")
                .HasColumnType("date");

            Builder.Property(x => x.StartTime)
                .HasColumnName("start_time")
                .HasColumnType("time");

            Builder.Property(x => x.EndTime)
                .HasColumnName("end_time")
                .HasColumnType("time");

            Builder.Property(x => x.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .HasDefaultValue(StaffShiftStatus.SCHEDULED)
                .IsRequired()
                .HasMaxLength(30);

            Builder.Property(x => x.StartedAt)
                .HasColumnName("started_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.FinishedAt)
                .HasColumnName("finished_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            Builder.Property(x => x.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");


        }
    }
}
