// Ánh xạ hóa đơn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Billing.Domain.Entities;

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Configurations;

public class InvoiceConfiguration
    : IEntityTypeConfiguration<Invoice>
{
    internal const string ActiveBookingIndex = "ux_invoice_active_booking";

    // Cấu hình bảng, cột và các ràng buộc cho hóa đơn.
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        // Ánh xạ hóa đơn tới bảng invoice trong schema billing.
        builder.ToTable("invoice", "billing", table =>
        {
            table.HasCheckConstraint("ck_invoice_status",
                "status IN ('DRAFT', 'UNPAID', 'PARTIALLY_PAID', 'PAID', 'CANCELLED')");
            table.HasCheckConstraint("ck_invoice_totals",
                "discount_amount >= 0 AND discount_amount <= subtotal AND total_amount = subtotal - discount_amount");
        });

        // Đặt mã hóa đơn làm khóa chính.
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.BookingId);
        builder.HasIndex(x => x.BookingId, ActiveBookingIndex).IsUnique().HasFilter("status <> 'CANCELLED'");
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAt);

        // Ánh xạ thuộc tính sang cột và quy định kiểu dữ liệu hoặc giá trị mặc định.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.BookingId)
            .HasColumnName("booking_id")
            .IsRequired();

        builder.Property(x => x.Subtotal)
            .HasColumnName("subtotal")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.DiscountAmount)
            .HasColumnName("discount_amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.TotalAmount)
            .HasColumnName("total_amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasColumnType("character varying")
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.FinishedAt)
            .HasColumnName("finished_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.PaidAt)
            .HasColumnName("paid_at")
            .HasColumnType("timestamp with time zone");

        // Khai báo quan hệ một hóa đơn có nhiều dòng chi tiết.
        builder.HasMany(x => x.Items)
            .WithOne(x => x.Invoice)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Khai báo quan hệ một hóa đơn có nhiều lần thanh toán.
        builder.HasMany(x => x.Payments)
            .WithOne(x => x.Invoice)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
