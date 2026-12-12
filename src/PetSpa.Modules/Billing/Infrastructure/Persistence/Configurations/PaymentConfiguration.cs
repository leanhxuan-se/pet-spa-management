// Ánh xạ giao dịch thanh toán sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Billing.Domain.Entities;

namespace PetSpa.Modules.Billing.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    internal const string IdempotencyIndex = "ux_payment_idempotency_key";
    internal const string TransactionReferenceIndex = "ux_payment_transaction_reference";

    // Cấu hình bảng, cột và các ràng buộc cho giao dịch thanh toán.
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        // 1. Cấu hình tên bảng và các ràng buộc.
        builder.ToTable("payment", "billing", table =>
        {
            table.HasCheckConstraint("ck_payment_amount", "amount > 0");
            table.HasCheckConstraint("ck_payment_status", "status IN ('PENDING', 'SUCCESS', 'FAILED', 'REFUNDED')");
            table.HasCheckConstraint("ck_payment_method",
                "payment_method IN ('CASH', 'BANK_TRANSFER') OR (idempotency_key IS NULL AND payment_method IN ('CARD', 'E_WALLET'))");
        });

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedOnAdd();

        builder.Property(x => x.InvoiceId)
            .HasColumnName("invoice_id")
            .IsRequired();

        builder.Property(x => x.Amount)
            .HasColumnName("amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(x => x.PaymentMethod)
            .HasColumnName("payment_method")
            .HasConversion<string>()
            .HasColumnType("character varying")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasColumnType("character varying")
            .IsRequired();

        builder.Property(x => x.TransactionReference)
            .HasColumnName("transaction_reference")
            .HasColumnType("character varying");

        builder.Property(x => x.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .HasMaxLength(255);

        builder.Property(x => x.PaidAt)
            .HasColumnName("paid_at")
            .HasColumnType("timestamp with time zone");

        builder.Property(x => x.CollectedByAccountId)
            .HasColumnName("collected_by_account_id");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        // 4. Cấu hình quan hệ hoặc chỉ mục.
        builder.HasIndex(x => x.InvoiceId);
        builder.HasIndex(x => x.IdempotencyKey).HasDatabaseName(IdempotencyIndex)
            .IsUnique().HasFilter("idempotency_key IS NOT NULL");
        builder.HasIndex(x => x.TransactionReference).HasDatabaseName(TransactionReferenceIndex)
            .IsUnique().HasFilter("transaction_reference IS NOT NULL");
    }
}
