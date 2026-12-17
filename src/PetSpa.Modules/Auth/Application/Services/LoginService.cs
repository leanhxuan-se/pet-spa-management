// Xử lý xác minh mật khẩu, phát hành và thu hồi JWT.
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Auth.Infrastructure.Persistence;
using PetSpa.Modules.Auth.Infrastructure.Tokens;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Application.Dtos;
using Microsoft.Extensions.Logging;

namespace PetSpa.Modules.Auth.Application.Services;

internal sealed class LoginService(
    AuthDbContext db,
    IPasswordHasher<Account> passwords,
    ICustomerAuthProfiles customers,
    IStaffAuthProfiles staff,
    JwtTokenService tokens,
    ILogger<LoginService> logger)
{
    // Sau MaxFailedLogins lần sai liên tiếp, tài khoản bị chặn đăng nhập mới trong LockoutDuration (D-08).
    internal const int MaxFailedLogins = 5;
    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Tên hai claim riêng của PetSpa trong JWT:
    // - token_version: tăng khi đăng xuất/đổi mật khẩu, làm mọi token cũ hết hiệu lực (D-04).
    // - profile_access_stamp: đổi khi hồ sơ đổi trạng thái hoặc vai trò, làm token cũ hết hiệu lực.
    internal const string TokenVersionClaim = "token_version";
    private const string ProfileAccessStampClaim = "profile_access_stamp";

    // Các vai trò nhân sự được phép đăng nhập.
    private static readonly string[] StaffLoginRoles =
        [AccountRoles.Staff, AccountRoles.Receptionist, AccountRoles.Manager, AccountRoles.Admin];

    // Xác minh thông tin đăng nhập, phát hành JWT và ghi nhận lần đăng nhập. Trả null nếu đăng nhập thất bại.
    public async Task<LoginResponse?> LoginAsync(string phone, string password, CancellationToken ct)
    {
        // 1. Tra tài khoản theo số đăng nhập.
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.LoginPhone == phone, ct);

        // 2. Luôn kiểm tra mật khẩu, kể cả khi không có tài khoản (khi đó so với một mật khẩu băm giả).
        //    Nhờ vậy thời gian phản hồi như nhau, kẻ xấu không đo được số điện thoại nào đã có tài khoản.
        var passwordResult = account is null
            ? passwords.VerifyHashedPassword(DummyCredential.Account, DummyCredential.Hash, password)
            : passwords.VerifyHashedPassword(account, account.PasswordHash, password);

        // 3. Từ chối nếu không có tài khoản, tài khoản bị tắt/khóa tạm, hoặc sai mật khẩu.
        //    Không ghi số điện thoại hay mật khẩu vào log; chỉ ghi mã tài khoản khi đã xác định được.
        if (account is null)
        {
            logger.LogInformation("Login failed: no account matches the submitted phone.");
            return null;
        }
        if (!CanLogin(account))
        {
            logger.LogWarning("Login rejected for account {AccountId}: disabled or locked until {LockedUntilUtc}.",
                account.Id, account.LockedUntilUtc);
            return null;
        }
        if (passwordResult == PasswordVerificationResult.Failed)
        {
            await RecordFailedLoginAsync(account, ct);
            return null;
        }

        // 4. Hồ sơ liên kết (khách hàng hoặc nhân viên) phải còn hoạt động.
        var profile = await GetActiveProfileAsync(account, ct);
        if (profile is null)
        {
            logger.LogWarning("Login rejected for account {AccountId}: the linked profile is not active.", account.Id);
            return null;
        }

        // 5. Tạo JWT chứa vai trò, định danh và phiên bản quyền truy cập.
        var isCustomer = account.CustomerId.HasValue;
        var type = isCustomer ? AccountTypes.Customer : AccountTypes.Staff;
        var profileIdClaim = isCustomer ? AuthClaimTypes.CustomerId : AuthClaimTypes.StaffId;
        var id = profile.Id.ToString(CultureInfo.InvariantCulture);
        var (token, expiresAt) = tokens.Generate([
            new(AuthClaimTypes.Subject, $"{type}:{id}"),
            new(AuthClaimTypes.Role, profile.Role),
            new(AuthClaimTypes.AccountType, type),
            new(profileIdClaim, id),
            new(AuthClaimTypes.AccountId, account.Id.ToString(CultureInfo.InvariantCulture)),
            new(TokenVersionClaim, account.TokenVersion.ToString(CultureInfo.InvariantCulture)),
            new(ProfileAccessStampClaim, profile.AccessStamp.ToString("D"))
        ]);

        // 6. Ghi lần đăng nhập và đặt lại bộ đếm sai bằng một câu UPDATE có điều kiện.
        //    Điều kiện WHERE bảo đảm tài khoản chưa bị đổi (mật khẩu, TokenVersion, bật/tắt, khóa)
        //    từ lúc đọc ở bước 1; nếu đã bị đổi thì không có dòng nào được cập nhật.
        //    Nếu thuật toán băm đã cũ (SuccessRehashNeeded) thì lưu luôn mật khẩu băm theo thuật toán mới.
        string? newHash = null;
        if (passwordResult == PasswordVerificationResult.SuccessRehashNeeded)
            newHash = passwords.HashPassword(account, password);

        var now = DateTimeOffset.UtcNow;
        var updated = await db.Accounts
            .Where(x => x.Id == account.Id && x.TokenVersion == account.TokenVersion && x.PasswordHash == account.PasswordHash
                && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set =>
            {
                // LastLoginAt chỉ tiến lên, không lùi khi hai lần đăng nhập ghi lệch thứ tự.
                set.SetProperty(x => x.LastLoginAt, x => x.LastLoginAt == null || x.LastLoginAt < now ? now : x.LastLoginAt)
                    .SetProperty(x => x.FailedLoginCount, 0);
                if (newHash is not null)
                    set.SetProperty(x => x.PasswordHash, newHash).SetProperty(x => x.UpdatedAt, now);
            }, ct);

        // 7. Không có dòng nào được cập nhật: tài khoản vừa đổi ở yêu cầu khác, từ chối để người dùng thử lại.
        if (updated == 0)
        {
            logger.LogWarning("Login for account {AccountId} lost a concurrent update and was rejected.", account.Id);
            return null;
        }

        logger.LogInformation("Account {AccountId} signed in as {Role}.", account.Id, profile.Role);
        return new(token, "Bearer", expiresAt, profile.Role, new(profile.Id, profile.FullName, profile.Phone));
    }

    // Tăng số lần sai trong một câu UPDATE nguyên tử; đủ MaxFailedLogins thì khóa tạm và đếm lại từ 0.
    // Làm trong DB (không đọc - sửa - ghi ở C#) để hai lần sai cùng lúc không ghi đè nhau.
    internal async Task RecordFailedLoginAsync(Account account, CancellationToken ct)
    {
        // 1. Cập nhật bộ đếm; tài khoản đang bị khóa tạm thì không đếm thêm.
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? lockedUntil = now + LockoutDuration;
        await db.Accounts
            .Where(x => x.Id == account.Id && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.LockedUntilUtc, x => x.FailedLoginCount + 1 >= MaxFailedLogins ? lockedUntil : x.LockedUntilUtc)
                .SetProperty(x => x.FailedLoginCount, x => x.FailedLoginCount + 1 >= MaxFailedLogins ? 0 : x.FailedLoginCount + 1), ct);

        // 2. Ghi log (dựa trên số lần sai đã đọc trước đó).
        var attempts = account.FailedLoginCount + 1;
        if (attempts >= MaxFailedLogins)
            logger.LogWarning("Account {AccountId} locked until {LockedUntilUtc} after {Attempts} failed logins.",
                account.Id, lockedUntil, MaxFailedLogins);
        else
            logger.LogInformation("Login failed for account {AccountId}: wrong password ({Attempts}/{MaxAttempts}).",
                account.Id, attempts, MaxFailedLogins);
    }

    // Đối chiếu JWT đã xác thực với trạng thái tài khoản và hồ sơ hiện tại.
    // Chữ ký JWT hợp lệ chưa đủ: token có thể đã bị thu hồi (đăng xuất, đổi mật khẩu, hồ sơ bị khóa).
    public async Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        // 1. Token phải có loại tài khoản hợp lệ, đúng một mã tài khoản và đúng một phiên bản token.
        if (!principal.HasValidAccount() || !ReadSession(principal, out var accountId, out var version))
            return false;

        // 2. Tài khoản phải còn bật, cùng TokenVersion và gắn đúng hồ sơ ghi trong token.
        //    Khóa tạm chỉ chặn đăng nhập mới; phiên đang dùng vẫn hợp lệ để người đoán mật khẩu không đá được chủ tài khoản ra.
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct);
        if (account is null || !account.IsEnabled || account.TokenVersion != version)
            return false;
        if (account.CustomerId != principal.GetCustomerId() || account.StaffId != principal.GetStaffId())
            return false;

        // 3. Hồ sơ phải còn hoạt động, vai trò trong token trùng vai trò hiện tại.
        var profile = await GetActiveProfileAsync(account, ct);
        if (profile is null || !principal.IsInRole(profile.Role))
            return false;

        // 4. Token phải có đúng một dấu quyền (access stamp) và dấu đó trùng với hồ sơ hiện tại.
        var stamps = principal.FindAll(ProfileAccessStampClaim).Select(x => x.Value).Take(2).ToArray();
        return stamps.Length == 1 && stamps[0] == profile.AccessStamp.ToString("D");
    }

    // Tăng phiên bản token để thu hồi các JWT hiện tại của tài khoản.
    public async Task<bool> LogoutAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        // 1. Đọc mã tài khoản và phiên bản token từ JWT.
        if (!ReadSession(principal, out var accountId, out var version))
            return false;

        // 2. Tăng TokenVersion nếu nó vẫn bằng phiên bản trong token (token chưa bị thu hồi trước đó).
        var updated = await db.Accounts
            .Where(x => x.Id == accountId && x.TokenVersion == version)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.TokenVersion, x => x.TokenVersion + 1)
                .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        return updated == 1;
    }

    // Lấy hồ sơ đang hoạt động tương ứng với loại tài khoản.
    private async Task<AccountProfile?> GetActiveProfileAsync(Account account, CancellationToken ct)
    {
        // 1. Tài khoản khách: chỉ trả hồ sơ khách hàng đang hoạt động.
        if (account.CustomerId.HasValue)
        {
            var customer = await customers.GetCustomerForAuthAsync(account.CustomerId.Value, ct);
            if (customer is null || !customer.IsActive || customer.Role != AccountRoles.Customer)
                return null;
            return customer;
        }

        // 2. Tài khoản nhân viên: chỉ trả hồ sơ đang hoạt động có vai trò nhân sự hợp lệ.
        if (!account.StaffId.HasValue)
            return null;

        var employee = await staff.GetStaffForAuthAsync(account.StaffId.Value, ct);
        if (employee is null || !employee.IsActive || !StaffLoginRoles.Contains(employee.Role))
            return null;
        return employee;
    }

    // Kiểm tra tài khoản đã bật và đã hết thời gian khóa, nếu có.
    private static bool CanLogin(Account account)
    {
        if (!account.IsEnabled)
            return false;
        return account.LockedUntilUtc is null || account.LockedUntilUtc <= DateTimeOffset.UtcNow;
    }

    // Đọc mã tài khoản và phiên bản token từ JWT; trả false nếu thiếu, trùng hoặc sai định dạng.
    private static bool ReadSession(ClaimsPrincipal principal, out long id, out long version)
    {
        var hasId = TryReadSingleNumber(principal, AuthClaimTypes.AccountId, out id);
        var hasVersion = TryReadSingleNumber(principal, TokenVersionClaim, out version);
        return hasId && hasVersion && id > 0;
    }

    // Token phải có đúng một claim loại `type`, và giá trị của nó là số nguyên không âm.
    private static bool TryReadSingleNumber(ClaimsPrincipal principal, string type, out long value)
    {
        value = 0;
        var claims = principal.FindAll(type).Take(2).ToArray();
        if (claims.Length != 1)
            return false;
        return long.TryParse(claims[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    // Tài khoản và mật khẩu băm giả, dùng ở bước 2 của LoginAsync khi không tìm thấy tài khoản.
    private static class DummyCredential
    {
        internal static readonly Account Account = new();
        internal static readonly string Hash = new PasswordHasher<Account>()
            .HashPassword(Account, Guid.NewGuid().ToString());
    }
}
