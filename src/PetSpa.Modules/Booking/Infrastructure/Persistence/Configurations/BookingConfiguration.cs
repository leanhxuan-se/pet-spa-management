// Ánh xạ lịch hẹn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Booking.Domain.Enums;

using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Infrastructure.Persistence.Configurations;

internal class BookingConfiguration: IEntityTypeConfiguration<BookingEntity>
{
    // Cấu hình bảng, cột và các ràng buộc cho lịch hẹn.
    public void Configure(EntityTypeBuilder<BookingEntity> builder)
    {
        // 1. Cấu hình tên bảng và các ràng buộc.
        builder.ToTable("booking", table =>
        {
            table.HasCheckConstraint("ck_booking_status",
                "status IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'CANCELLED')");
            table.HasCheckConstraint("ck_booking_check_out_order",
                "check_out IS NULL OR check_in IS NULL OR check_out >= check_in");
        });

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);
        // Đăng ký chỉ mục phục vụ tra cứu hoặc áp dụng tính duy nhất.
        builder.HasIndex(x => x.CustomerId);
        builder.HasIndex(x => x.PetId);
        builder.HasIndex(x => x.BookingTime);
        builder.HasIndex(x => x.ContactPhone);
        builder.HasIndex(x => x.Status);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.CustomerId)
            .HasColumnName("customer_id")
            .IsRequired();

        builder.Property(x => x.PetId)
            .HasColumnName("pet_id")
            .IsRequired();

        builder.Property(x => x.BookingTime)
            .HasColumnName("booking_time")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.CheckIn)
            .HasColumnName("check_in")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.CheckOut)
            .HasColumnName("check_out")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.ContactName)
            .HasColumnName("contact_name")
            .HasMaxLength(150);

        builder.Property(x => x.ContactPhone)
            .HasColumnName("contact_phone")
            .HasMaxLength(30);

        builder.Property(x => x.SessionsCreatedAt)
            .HasColumnName("sessions_created_at")
            .HasColumnType("timestamp with time zone");


        builder.Property(x => x.CancelledAt)
            .HasColumnName("cancelled_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.CancelledByAccountId)
            .HasColumnName("cancelled_by_account_id");


        builder.Property(x => x.Note)
            .HasColumnName("note")
            .HasColumnType("text");

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(30)
            .HasDefaultValue(BookingStatus.PENDING)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("NOW()");

    }
}
