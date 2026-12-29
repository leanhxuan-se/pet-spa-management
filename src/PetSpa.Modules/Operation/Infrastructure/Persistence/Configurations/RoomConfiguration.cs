// Ánh xạ phòng dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Configurations;

internal class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    // Cấu hình bảng, cột và các ràng buộc cho phòng dịch vụ.
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        // 1. Cấu hình tên bảng và các ràng buộc.
        builder.ToTable("room", table =>
            table.HasCheckConstraint("ck_room_status", "status IN ('AVAILABLE', 'UNAVAILABLE', 'MAINTENANCE')"));

        // 2. Cấu hình khóa chính.
        builder.HasKey(x => x.Id);

        // 3. Cấu hình các cột và kiểu dữ liệu.
        builder.Property(x => x.Id)
            .HasColumnName("id")
            .HasColumnType("bigint")
            .UseIdentityByDefaultColumn();

        builder.Property(x => x.RoomName)
            .HasColumnName("room_name")
            .HasMaxLength(100)
            .IsRequired();

        // 4. Cấu hình quan hệ hoặc chỉ mục.
        builder.HasIndex(x => x.RoomName).IsUnique();

        builder.Property(x => x.RoomType)
            .HasColumnName("room_type")
            .HasMaxLength(50);

        builder.Property(x => x.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasDefaultValue(RoomStatus.AVAILABLE)
            .IsRequired()
            .HasMaxLength(30);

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
