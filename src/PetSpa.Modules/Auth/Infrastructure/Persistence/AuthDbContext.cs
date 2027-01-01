// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module xác thực.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Auth.Domain.Entities;

namespace PetSpa.Modules.Auth.Infrastructure.Persistence;

internal sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    internal const string Schema = "petspa_auth";
    public DbSet<Account> Accounts => Set<Account>();

    // Ánh xạ bảng tài khoản và ràng buộc mỗi tài khoản liên kết đúng một loại hồ sơ.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Đặt schema và yêu cầu mỗi tài khoản gắn với đúng một loại hồ sơ.
        modelBuilder.HasDefaultSchema(Schema);
        var account = modelBuilder.Entity<Account>();
        // Chọn bảng và khai báo các điều kiện dữ liệu áp dụng ở cơ sở dữ liệu.
        account.ToTable("accounts", table => table.HasCheckConstraint("ck_accounts_profile",
            "(customer_id IS NOT NULL AND customer_id > 0 AND staff_id IS NULL) OR " +
            "(staff_id IS NOT NULL AND staff_id > 0 AND customer_id IS NULL)"));
        // Ánh xạ thông tin đăng nhập, phiên bản token và các mốc thời gian.
        account.Property(x => x.Id).HasColumnName("id");
        account.Property(x => x.LoginPhone).HasColumnName("login_phone").HasMaxLength(30).IsRequired();
        account.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
        account.Property(x => x.CustomerId).HasColumnName("customer_id");
        account.Property(x => x.StaffId).HasColumnName("staff_id");
        account.Property(x => x.IsEnabled).HasColumnName("is_enabled").HasDefaultValue(true);
        account.Property(x => x.TokenVersion).HasColumnName("token_version").HasDefaultValue(0L).IsConcurrencyToken();
        account.Property(x => x.LockedUntilUtc).HasColumnName("locked_until_utc");
        account.Property(x => x.FailedLoginCount).HasColumnName("failed_login_count").HasDefaultValue(0);
        account.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        account.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        account.Property(x => x.LastLoginAt).HasColumnName("last_login_at");
        // Áp dụng tính duy nhất cho số đăng nhập và các mã hồ sơ.
        account.HasIndex(x => x.LoginPhone).IsUnique();
        account.HasIndex(x => x.CustomerId).IsUnique();
        account.HasIndex(x => x.StaffId).IsUnique();
    }
}
