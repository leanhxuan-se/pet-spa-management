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
    // Sau MaxFailedLogins lần sai liên tiếp, tài khoản bị chặn đăng nhập mới trong LockoutDuration.
    internal const int MaxFailedLogins = 5;
    internal static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    internal const string AccountIdClaim = "account_id";
    internal const string TokenVersionClaim = "token_version";
    private const string ProfileAccessStampClaim = "profile_access_stamp";

    // Xác minh thông tin đăng nhập, phát hành JWT và ghi nhận lần đăng nhập.
    public async Task<LoginResponse?> LoginAsync(string phone, string password, CancellationToken ct)
    {
        // Tra tài khoản và xác minh mật khẩu, dùng dữ liệu băm giả khi tài khoản vắng mặt.
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.LoginPhone == phone, ct);
        var passwordResult = passwords.VerifyHashedPassword(
            account ?? DummyCredential.Account, account?.PasswordHash ?? DummyCredential.Hash, password);
        // Không ghi số điện thoại hay mật khẩu vào log; chỉ ghi mã tài khoản khi đã xác định được.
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

        // Kiểm tra hồ sơ liên kết còn hoạt động.
        var profile = await GetActiveProfileAsync(account, ct);
        if (profile is null)
        {
            logger.LogWarning("Login rejected for account {AccountId}: the linked profile is not active.", account.Id);
            return null;
        }

        // Tạo JWT chứa vai trò, định danh và phiên bản quyền truy cập.
        var type = account.CustomerId.HasValue ? AccountTypes.Customer : AccountTypes.Staff;
        var id = profile.Id.ToString(CultureInfo.InvariantCulture);
        var (token, expiresAt) = tokens.Generate([
            new(AuthClaimTypes.Subject, $"{type}:{id}"),
            new(AuthClaimTypes.Role, profile.Role),
            new(AuthClaimTypes.AccountType, type),
            new(account.CustomerId.HasValue ? AuthClaimTypes.CustomerId : AuthClaimTypes.StaffId, id),
            new(AccountIdClaim, account.Id.ToString(CultureInfo.InvariantCulture)),
            new(TokenVersionClaim, account.TokenVersion.ToString(CultureInfo.InvariantCulture)),
            new(ProfileAccessStampClaim, profile.AccessStamp.ToString("D"))
        ]);

        // Nâng cấp mật khẩu băm khi cần và chỉ ghi lần đăng nhập nếu phiên bản tài khoản vẫn khớp.
        var newHash = passwordResult == PasswordVerificationResult.SuccessRehashNeeded
            ? passwords.HashPassword(account, password) : null;
        var now = DateTimeOffset.UtcNow;
        var updated = await db.Accounts
            .Where(x => x.Id == account.Id && x.TokenVersion == account.TokenVersion && x.PasswordHash == account.PasswordHash
                && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set =>
            {
                set.SetProperty(x => x.LastLoginAt, x => x.LastLoginAt == null || x.LastLoginAt < now ? now : x.LastLoginAt)
                    .SetProperty(x => x.FailedLoginCount, 0);
                if (newHash is not null)
                    set.SetProperty(x => x.PasswordHash, newHash).SetProperty(x => x.UpdatedAt, now);
            }, ct);
        if (updated == 0)
        {
            logger.LogWarning("Login for account {AccountId} lost a concurrent update and was rejected.", account.Id);
            return null;
        }

        logger.LogInformation("Account {AccountId} signed in as {Role}.", account.Id, profile.Role);
        return new(token, "Bearer", expiresAt, profile.Role, new(profile.Id, profile.FullName, profile.Phone));
    }

    // Tăng số lần sai trong một câu UPDATE nguyên tử; đủ MaxFailedLogins thì khóa tạm và đếm lại từ 0.
    private async Task RecordFailedLoginAsync(Account account, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? lockedUntil = now + LockoutDuration;
        await db.Accounts
            .Where(x => x.Id == account.Id && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.LockedUntilUtc, x => x.FailedLoginCount + 1 >= MaxFailedLogins ? lockedUntil : x.LockedUntilUtc)
                .SetProperty(x => x.FailedLoginCount, x => x.FailedLoginCount + 1 >= MaxFailedLogins ? 0 : x.FailedLoginCount + 1), ct);

        if (account.FailedLoginCount + 1 >= MaxFailedLogins)
            logger.LogWarning("Account {AccountId} locked until {LockedUntilUtc} after {Attempts} failed logins.",
                account.Id, lockedUntil, MaxFailedLogins);
        else
            logger.LogInformation("Login failed for account {AccountId}: wrong password ({Attempts}/{MaxAttempts}).",
                account.Id, account.FailedLoginCount + 1, MaxFailedLogins);
    }

    // Đối chiếu JWT đã xác thực với trạng thái tài khoản và hồ sơ hiện tại.
    public async Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        // Kiểm tra loại tài khoản và các claim nhận diện phiên.
        if (!principal.HasValidAccount() || !ReadSession(principal, out var accountId, out var version))
            return false;

        // Đối chiếu phiên bản, trạng thái và hồ sơ gắn với tài khoản.
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, ct);
        // Khóa tạm chỉ chặn đăng nhập mới; phiên đang dùng vẫn hợp lệ để người đoán mật khẩu không đá được chủ tài khoản ra.
        if (account is null || !account.IsEnabled || account.TokenVersion != version ||
            account.CustomerId != principal.GetCustomerId() || account.StaffId != principal.GetStaffId())
            return false;

        // Đối chiếu vai trò và dấu quyền trong token với hồ sơ hiện tại.
        var profile = await GetActiveProfileAsync(account, ct);
        return profile is not null && principal.IsInRole(profile.Role) &&
            principal.FindAll(ProfileAccessStampClaim).Select(x => x.Value).Take(2)
                .SequenceEqual([profile.AccessStamp.ToString("D")]);
    }

    // Tăng phiên bản token để thu hồi các JWT hiện tại của tài khoản.
    public async Task<bool> LogoutAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (!ReadSession(principal, out var accountId, out var version))
            return false;

        return await db.Accounts.Where(x => x.Id == accountId && x.TokenVersion == version)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.TokenVersion, x => x.TokenVersion + 1)
                .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct) == 1;
    }

    // Lấy hồ sơ đang hoạt động tương ứng với loại tài khoản.
    private async Task<AccountProfile?> GetActiveProfileAsync(Account account, CancellationToken ct)
    {
        // Với tài khoản khách, chỉ trả hồ sơ khách hàng đang hoạt động.
        if (account.CustomerId is long customerId)
        {
            var customer = await customers.GetCustomerForAuthAsync(customerId, ct);
            return customer is { IsActive: true, Role: AccountRoles.Customer } ? customer : null;
        }
        // Với tài khoản nhân viên, chỉ trả hồ sơ hoạt động có vai trò hợp lệ.
        if (account.StaffId is not long staffId)
            return null;

        var employee = await staff.GetStaffForAuthAsync(staffId, ct);
        return employee is { IsActive: true, Role: AccountRoles.Staff or AccountRoles.Receptionist or AccountRoles.Manager or AccountRoles.Admin }
            ? employee : null;
    }

    // Kiểm tra tài khoản đã bật và đã hết thời gian khóa, nếu có.
    private static bool CanLogin(Account account) =>
        account.IsEnabled && (account.LockedUntilUtc is null || account.LockedUntilUtc <= DateTimeOffset.UtcNow);

    // Đọc và kiểm tra mã tài khoản cùng phiên bản token.
    private static bool ReadSession(ClaimsPrincipal principal, out long id, out long version)
    {
        // Đọc một claim duy nhất và chuyển giá trị sang số nguyên.
        static bool Read(ClaimsPrincipal principal, string type, out long value)
        {
            var claims = principal.FindAll(type).Take(2).ToArray();
            value = 0;
            return claims.Length == 1 && long.TryParse(claims[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        var validId = Read(principal, AccountIdClaim, out id);
        return Read(principal, TokenVersionClaim, out version) && validId && id > 0;
    }

    private static class DummyCredential
    {
        internal static readonly Account Account = new();
        internal static readonly string Hash = new PasswordHasher<Account>()
            .HashPassword(Account, Guid.NewGuid().ToString());
    }
}
