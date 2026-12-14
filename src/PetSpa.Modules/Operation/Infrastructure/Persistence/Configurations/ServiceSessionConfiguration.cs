// Ánh xạ phiên dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations
{
    internal class ServiceSessionConfiguration: IEntityTypeConfiguration<ServiceSession>
    {
        // Cấu hình bảng, cột và các ràng buộc cho phiên dịch vụ.
        public void Configure(EntityTypeBuilder<ServiceSession> Builder)
        {
            // 1. Cấu hình tên bảng và các ràng buộc.
            Builder.ToTable("service_session", table =>
            {
                table.HasCheckConstraint("ck_service_session_status", "status IN ('WAITING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')");
                // Phiên INTERRUPTED luôn có lý do và thời điểm dừng; phiên khác không mang dữ liệu sự cố.
                table.HasCheckConstraint(
                    "ck_service_session_incident",
                    "(status = 'INTERRUPTED') = (incident_reason IS NOT NULL AND interrupted_at IS NOT NULL)");
                table.HasCheckConstraint(
                    "ck_service_session_expected_time_order",
                    "expected_start_at IS NULL OR expected_finish_at IS NULL OR expected_finish_at >= expected_start_at");
                table.HasCheckConstraint(
                    "ck_service_session_actual_time_order",
                    "started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at");
            });

            // 2. Cấu hình khóa chính.
            Builder.HasKey(x => x.Id);

            // 3. Cấu hình các cột và kiểu dữ liệu.
            Builder.Property(x => x.Id)
                .HasColumnName("id")
                .HasColumnType("bigint")
                .UseIdentityByDefaultColumn();

            Builder.Property(x => x.BookingDetailId)
                .HasColumnName("booking_details_id");


            // 4. Cấu hình quan hệ hoặc chỉ mục.
            Builder.HasIndex(x => x.BookingDetailId).IsUnique();
            // Hàng chờ của quầy chỉ đọc các phiên còn mở (D-25), nên chỉ mục bỏ qua phiên đã đóng.
            Builder.HasIndex(x => x.BookingDetailId, "ix_service_session_open_queue")
                .HasFilter("queue_closed_at IS NULL");
            Builder.HasIndex(x => x.RoomId);
            Builder.HasIndex(x => x.Status);

            // Khai báo quan hệ và khóa ngoại với các bảng liên quan.
            Builder.HasOne(x => x.Room)
                .WithMany(y => y.ServiceSessions)
                .HasForeignKey(z => z.RoomId)
                .HasConstraintName("fk_service_session_room")
                .OnDelete(DeleteBehavior.Restrict);

            Builder.Property(x => x.RoomId)
                .HasColumnName("room_id");

            Builder.Property(x => x.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .HasDefaultValue(ServiceSessionStatus.WAITING)
                .IsRequired()
                .HasMaxLength(30);

            Builder.Property(x => x.ExpectedStartAt)
                .HasColumnName("expected_start_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.ExpectedFinishAt)
                .HasColumnName("expected_finish_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.StartedAt)
                .HasColumnName("started_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.FinishedAt)
                .HasColumnName("finished_at")
                .HasColumnType("timestamp with time zone");

            Builder.Property(x => x.IncidentReason)
                .HasColumnName("incident_reason")
                .HasMaxLength(500);

            Builder.Property(x => x.InterruptedAt)
                .HasColumnName("interrupted_at")
                .HasColumnType("timestamp with time zone");

            // ID logic sang Auth, không FK.
            Builder.Property(x => x.InterruptedByAccountId)
                .HasColumnName("interrupted_by_account_id");

            Builder.Property(x => x.QueueClosedAt)
                .HasColumnName("queue_closed_at")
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
