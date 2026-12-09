// Lưu thông tin đăng nhập, liên kết hồ sơ và phiên bản token của tài khoản.
namespace PetSpa.Modules.Auth.Infrastructure.Persistence;

internal sealed class Account
{
    public long Id { get; set; }
    public string LoginPhone { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public long? CustomerId { get; set; }
    public long? StaffId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public long TokenVersion { get; set; }
    public DateTimeOffset? LockedUntilUtc { get; set; }
    // Số lần đăng nhập sai liên tiếp; về 0 khi đăng nhập đúng hoặc khi bị khóa tạm.
    public int FailedLoginCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}
