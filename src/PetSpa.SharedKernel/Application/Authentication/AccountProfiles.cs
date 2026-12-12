// Xử lý dữ liệu hồ sơ xác thực, hợp đồng tra cứu và quy tắc quản trị tài khoản nhân viên.
using System.Data.Common;
using System.Security.Claims;

namespace PetSpa.SharedKernel.Application.Authentication;

public sealed record AccountProfile(long Id, string FullName, string Phone, bool IsActive, string Role, Guid AccessStamp);

public interface ICustomerAuthProfiles
{
    // Tra hồ sơ khách hàng bằng số điện thoại đã chuẩn hóa khi đăng ký.
    Task<AccountProfile?> FindForRegistrationByPhoneAsync(string normalizedPhone, CancellationToken ct);
    // Đọc hồ sơ xác thực tương ứng với mã khách hàng.
    Task<AccountProfile?> GetCustomerForAuthAsync(long customerId, CancellationToken ct);
}

public interface IStaffAuthProfiles
{
    // Đọc hồ sơ xác thực tương ứng với mã nhân viên.
    Task<AccountProfile?> GetStaffForAuthAsync(long staffId, CancellationToken ct);
    // Lấy danh sách mã quản trị viên đang hoạt động.
    Task<long[]> GetActiveAdminIdsAsync(CancellationToken ct);
}

public interface IStaffAccountGuard
{
    // Kiểm tra người gọi còn quyền quản lý tài khoản nhân viên.
    Task<bool> CanActAsync(ClaimsPrincipal actor, CancellationToken ct);
    // Kiểm tra có thể vô hiệu hóa quản trị viên mà vẫn giữ quyền quản trị.
    Task<bool> CanDeactivateAdminAsync(long staffId, CancellationToken ct);
}

// Giữ số đăng nhập khớp số điện thoại hồ sơ. Bên gọi truyền giao dịch đang sửa hồ sơ và chịu trách nhiệm commit;
// trả false khi số đang là số đăng nhập của tài khoản khác, khi đó bên gọi phải hoàn tác giao dịch.
public interface IAccountLoginPhones
{
    // Đổi số đăng nhập của tài khoản gắn với khách hàng, nếu có tài khoản.
    Task<bool> TryChangeForCustomerAsync(long customerId, string phone, DbTransaction transaction, CancellationToken ct);
    // Đổi số đăng nhập của tài khoản gắn với nhân viên, nếu có tài khoản.
    Task<bool> TryChangeForStaffAsync(long staffId, string phone, DbTransaction transaction, CancellationToken ct);
}

public static class StaffAccountAdministration
{
    // Dùng chung cho các giao dịch PostgreSQL đổi vai trò, trạng thái hoặc tài khoản nhân viên.
    public const long AdvisoryLockKey = 7200151037;

    // Kiểm tra vai trò người quản lý có được thao tác trên vai trò đích.
    public static bool CanManageRole(string? actorRole, string targetRole) =>
        actorRole == AccountRoles.Admin ||
        actorRole == AccountRoles.Manager && targetRole is AccountRoles.Staff or AccountRoles.Receptionist;
}
