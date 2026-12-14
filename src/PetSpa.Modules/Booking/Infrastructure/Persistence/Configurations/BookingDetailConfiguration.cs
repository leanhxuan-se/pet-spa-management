// Ánh xạ chi tiết dịch vụ của lịch hẹn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Infrastructure.Persistence.Configurations
{
    public class BookingDetailConfiguration: IEntityTypeConfiguration<BookingDetail>
    {
        // Cấu hình bảng, cột và các ràng buộc cho chi tiết dịch vụ của lịch hẹn.
        public void Configure(EntityTypeBuilder<BookingDetail> Builder)
        {
            // 1. Cấu hình tên bảng và các ràng buộc.
            Builder.ToTable("booking_details", table =>
            {
                table.HasCheckConstraint("ck_booking_details_status",
                    "status IN ('ASSIGNED', 'WORKING', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')");
                table.HasCheckConstraint("ck_booking_details_unit_price", "unit_price >= 0");
            });

            // 2. Cấu hình khóa chính.
            Builder.HasKey(x => x.Id);

            // 3. Cấu hình các cột và kiểu dữ liệu.
            Builder.Property(x => x.Id)
                .HasColumnName("id")
                .UseIdentityByDefaultColumn();

            

            // Khai báo quan hệ một lịch hẹn có nhiều chi tiết dịch vụ.
            Builder.HasOne(x => x.Booking)
                .WithMany(y => y.BookingDetails)
                .HasForeignKey(z => z.BookingId)
                .HasConstraintName("fk_booking_detail_booking") 
                .OnDelete(DeleteBehavior.Restrict);

            Builder.Property(x => x.BookingId)
                .HasColumnName("booking_id");

            Builder.Property(x => x.ServiceOptionsId)
                .HasColumnName("service_options_id");

            Builder.Property(x => x.UnitPrice)
                .HasColumnName("unit_price")
                .HasPrecision(18, 2);

            Builder.Property(x => x.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .HasMaxLength(30)
                .HasDefaultValue(BookingDetailStatus.ASSIGNED)
                .IsRequired();

            Builder.Property(x => x.HandedOffAt)
                .HasColumnName("handed_off_at")
                .HasColumnType("timestamp with time zone");
        }
    }
}
