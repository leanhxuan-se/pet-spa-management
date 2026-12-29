// Ánh xạ dòng chi tiết hóa đơn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Billing.Domain.Entities;

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Configurations;

internal class InvoiceItemConfiguration
    : IEntityTypeConfiguration<InvoiceItem>
{
    // Cấu hình bảng, cột và các ràng buộc cho dòng chi tiết hóa đơn.
    public void Configure(EntityTypeBuilder<InvoiceItem> builder)
    {
        // 1. Cấu hình tên bảng và các ràng buộc.
        builder.ToTable("invoice_item", "billing", table => table.HasCheckConstraint(
            "ck_invoice_item_unit_price", "unit_price >= 0"));

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.InvoiceId)
            .HasColumnName("invoice_id")
            .IsRequired();

        builder.Property(x => x.BookingDetailId)
            .HasColumnName("booking_details_id")
            .IsRequired();

        builder.Property(x => x.Description)
            .HasColumnName("description")
            .HasColumnType("text")
            .IsRequired();


        builder.Property(x => x.UnitPrice)
            .HasColumnName("unit_price")
            .HasPrecision(18, 2)
            .IsRequired();


        // 4. Cấu hình quan hệ hoặc chỉ mục.
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.BookingDetailId);
    }
}
