// Xử lý cấp mã kích hoạt cho khách hàng và quản lý tài khoản đăng nhập.
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using PetSpa.Modules.Auth.Infrastructure.Persistence;
using PetSpa.Modules.Auth.Infrastructure.Tokens;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Auth.Application.Services;

internal sealed class AccountService(
    AuthDbContext db,
    IPasswordHasher<Account> passwords,
    ICustomerAuthProfiles customers,
    IStaffAuthProfiles staff,
    ActivationTokens activation,
    PasswordResetTokens passwordResets,
    LoginService sessions,
    ILogger<AccountService> logger) : IStaffAccountGuard
{
    // Phát hành mã kích hoạt cho hồ sơ khách hàng đang hoạt động.
    public async Task<string?> IssueActivationAsync(long customerId, CancellationToken ct)
    {
        var profile = await customers.GetCustomerForAuthAsync(customerId, ct);
        if (profile is not { IsActive: true } || !AccountPhone.IsVietnameseMobile(profile.Phone) ||
            await db.Accounts.AnyAsync(x => x.CustomerId == customerId, ct))
            return null;

        return activation.Issue(customerId, AccountPhone.Normalize(profile.Phone));
    }

    // Kiểm tra mã kích hoạt và liên kết tài khoản mới với hồ sơ khách hàng.
    public async Task<AccountChange> RegisterAsync(string phone, string password, string token, CancellationToken ct)
    {
        var profile = await customers.FindForRegistrationByPhoneAsync(phone, ct);
        if (profile is not { IsActive: true } || !activation.Matches(token, profile.Id, phone))
            return new(AccountChangeStatus.Invalid);

        return await InsertAsync(new Account { LoginPhone = phone, CustomerId = profile.Id }, password, ct);
    }

    // Phát hành mã đặt lại mật khẩu cho khách đã có tài khoản đang bật; trả null nếu không đủ điều kiện.
    public async Task<string?> IssuePasswordResetAsync(long customerId, ClaimsPrincipal actor, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (account is not { IsEnabled: true } ||
            await customers.GetCustomerForAuthAsync(customerId, ct) is not { IsActive: true })
            return null;

        // Người cấp mã có thể tự đặt mật khẩu mới, nên ghi lại ai đã cấp.
        logger.LogInformation("Password reset code for account {AccountId} issued by account {ActorAccountId}.",
            account.Id, actor.GetAccountId());
        return passwordResets.Issue(account.Id, account.LoginPhone, account.TokenVersion);
    }

    // Đặt mật khẩu mới bằng mã còn hiệu lực, gỡ khóa tạm và thu hồi mọi phiên cũ của khách.
    public async Task<AccountChangeStatus> ResetCustomerPasswordAsync(string phone, string password, string token, CancellationToken ct)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.LoginPhone == phone && x.CustomerId != null, ct);
        if (account is not { IsEnabled: true, CustomerId: { } customerId } ||
            !passwordResets.Matches(token, account.Id, phone, account.TokenVersion) ||
            await customers.GetCustomerForAuthAsync(customerId, ct) is not { IsActive: true })
            return AccountChangeStatus.Invalid;

        account.PasswordHash = passwords.HashPassword(account, password);
        account.LockedUntilUtc = null;
        account.FailedLoginCount = 0;
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Mã đã được dùng hoặc phiên bản token vừa đổi ở yêu cầu khác.
            return AccountChangeStatus.Invalid;
        }

        logger.LogInformation("Account {AccountId} reset its password with a front-desk code.", account.Id);
        return AccountChangeStatus.Success;
    }

    // Tài khoản đang đăng nhập tự đổi mật khẩu: phải nhập đúng mật khẩu hiện tại, thành công thì thu hồi mọi token cũ.
    // Forbidden = phiên không còn hợp lệ; Invalid = mật khẩu hiện tại sai hoặc mật khẩu mới trùng mật khẩu cũ.
    public async Task<AccountChangeStatus> ChangeOwnPasswordAsync(
        ClaimsPrincipal actor, string currentPassword, string newPassword, CancellationToken ct)
    {
        if (actor.GetAccountId() is not { } accountId || !await sessions.ValidateAsync(actor, ct))
            return AccountChangeStatus.Forbidden;

        var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == accountId && x.IsEnabled, ct);
        if (account is null)
            return AccountChangeStatus.Forbidden;

        // Sai mật khẩu hiện tại tính vào bộ đếm sai để token bị lộ không dùng được để dò mật khẩu.
        var verified = passwords.VerifyHashedPassword(account, account.PasswordHash, currentPassword);
        if (verified == PasswordVerificationResult.Failed)
        {
            await sessions.RecordFailedLoginAsync(account, ct);
            return AccountChangeStatus.Invalid;
        }
        if (currentPassword == newPassword)
            return AccountChangeStatus.Invalid;

        account.PasswordHash = passwords.HashPassword(account, newPassword);
        account.FailedLoginCount = 0;
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Phiên bản token vừa đổi ở yêu cầu khác (đăng xuất, đổi mật khẩu song song).
            return AccountChangeStatus.Forbidden;
        }

        logger.LogInformation("Account {AccountId} changed its own password.", account.Id);
        return AccountChangeStatus.Success;
    }

    // Tạo tài khoản đăng nhập cho nhân viên thuộc phạm vi quản lý.
    public async Task<AccountChange> CreateStaffAsync(long staffId, string password, ClaimsPrincipal actor, CancellationToken ct)
    {
        // Mở giao dịch và khóa các thay đổi quyền nhân viên.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockStaffChangesAsync(ct);
        if (!await CanActAsync(actor, ct))
            return new(AccountChangeStatus.Forbidden);

        // Đọc hồ sơ đích và kiểm tra phạm vi quản lý.
        var profile = await staff.GetStaffForAuthAsync(staffId, ct);
        if (profile is null)
            return new(AccountChangeStatus.Missing);
        if (!StaffAccountAdministration.CanManageRole(actor.FindFirst(AuthClaimTypes.Role)?.Value, profile.Role))
            return new(AccountChangeStatus.Forbidden);
        if (!profile.IsActive)
            return new(AccountChangeStatus.Conflict);

        // Chuẩn hóa số điện thoại, lưu tài khoản và xác nhận giao dịch khi thành công.
        var phone = AccountPhone.Normalize(profile.Phone);
        if (phone.Length is 0 or > 30)
            return new(AccountChangeStatus.Invalid);

        var result = await InsertAsync(new Account { LoginPhone = phone, StaffId = staffId }, password, ct);
        if (result.Status == AccountChangeStatus.Success)
            await transaction.CommitAsync(ct);
        return result;
    }

    // Đổi mật khẩu hoặc trạng thái đăng nhập của tài khoản nhân viên.
    public async Task<AccountChangeStatus> UpdateStaffAsync(
        long staffId, string? password, bool? isEnabled, ClaimsPrincipal actor, CancellationToken ct)
    {
        // Lấy khóa trước khi kiểm tra lại quyền người thao tác.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockStaffChangesAsync(ct);
        if (!await CanActAsync(actor, ct))
            return AccountChangeStatus.Forbidden;

        // Xác minh vai trò, trạng thái hồ sơ và tài khoản đích.
        var profile = await staff.GetStaffForAuthAsync(staffId, ct);
        if (profile is null)
            return AccountChangeStatus.Missing;
        if (!StaffAccountAdministration.CanManageRole(actor.FindFirst(AuthClaimTypes.Role)?.Value, profile.Role))
            return AccountChangeStatus.Forbidden;
        if (isEnabled == true && !profile.IsActive)
            return AccountChangeStatus.Conflict;

        var account = await db.Accounts.SingleOrDefaultAsync(x => x.StaffId == staffId, ct);
        if (account is null)
            return AccountChangeStatus.Missing;
        // Giữ ít nhất một quản trị viên có thể đăng nhập.
        if (isEnabled == false && profile is { Role: AccountRoles.Admin, IsActive: true } &&
            !await CanDeactivateAdminAsync(staffId, ct))
            return AccountChangeStatus.Conflict;

        // Áp dụng thay đổi và tăng phiên bản token để thu hồi các phiên cũ.
        if (password is not null)
            account.PasswordHash = passwords.HashPassword(account, password);
        if (isEnabled.HasValue)
            account.IsEnabled = isEnabled.Value;
        if (isEnabled == true || password is not null)
        {
            // Bật lại hoặc đặt lại mật khẩu thì gỡ khóa tạm và đếm lại số lần sai.
            account.LockedUntilUtc = null;
            account.FailedLoginCount = 0;
        }
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;
        // Lưu thay đổi, xử lý xung đột đồng thời và xác nhận giao dịch.
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AccountChangeStatus.Conflict;
        }
        await transaction.CommitAsync(ct);
        return AccountChangeStatus.Success;
    }

    // Kiểm tra hệ thống còn quản trị viên có thể đăng nhập sau khi vô hiệu hóa tài khoản.
    public async Task<bool> CanDeactivateAdminAsync(long staffId, CancellationToken ct)
    {
        // Xác định các quản trị viên có hồ sơ và tài khoản còn hiệu lực.
        var now = DateTimeOffset.UtcNow;
        var activeAdmins = await staff.GetActiveAdminIdsAsync(ct);
        var enabledAdmins = db.Accounts.Where(x => x.StaffId.HasValue && activeAdmins.Contains(x.StaffId.Value)
            && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now));
        // Cho phép thay đổi nếu tài khoản đích đã không hợp lệ hoặc còn quản trị viên khác.
        return !await enabledAdmins.AnyAsync(x => x.StaffId == staffId, ct) ||
            await enabledAdmins.AnyAsync(x => x.StaffId != staffId, ct);
    }

    // Kiểm tra lại quyền quản lý tài khoản bằng hồ sơ và tài khoản hiện tại.
    public async Task<bool> CanActAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.CanManageStaff() && await sessions.ValidateAsync(actor, ct);

    // Dùng khóa giao dịch PostgreSQL để tuần tự hóa thay đổi quyền nhân viên.
    private Task LockStaffChangesAsync(CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock({StaffAccountAdministration.AdvisoryLockKey})", ct);

    // Băm mật khẩu, lưu tài khoản và trả xung đột nếu vi phạm ràng buộc duy nhất.
    private async Task<AccountChange> InsertAsync(Account account, string password, CancellationToken ct)
    {
        // Băm mật khẩu trước khi đưa tài khoản vào DbContext.
        account.PasswordHash = passwords.HashPassword(account, password);
        db.Accounts.Add(account);
        // Ghi tài khoản và ánh xạ lỗi trùng thành kết quả xung đột.
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(account).State = EntityState.Detached;
            return new(AccountChangeStatus.Conflict);
        }

        return new(AccountChangeStatus.Success, account.CustomerId ?? account.StaffId);
    }
}

internal enum AccountChangeStatus { Success, Invalid, Missing, Conflict, Forbidden }

internal sealed record AccountChange(AccountChangeStatus Status, long? ProfileId = null);
