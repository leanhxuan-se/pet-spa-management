// Xử lý cấp mã kích hoạt cho khách hàng và quản lý tài khoản đăng nhập.
using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
    // Phát hành mã kích hoạt cho hồ sơ khách hàng đang hoạt động; trả null nếu không đủ điều kiện.
    public async Task<string?> IssueActivationAsync(long customerId, CancellationToken ct)
    {
        // 1. Hồ sơ khách phải còn hoạt động và có số di động Việt Nam (số này sẽ là số đăng nhập).
        var profile = await customers.GetCustomerForAuthAsync(customerId, ct);
        if (profile is null || !profile.IsActive || !AccountPhone.IsVietnameseMobile(profile.Phone))
            return null;

        // 2. Khách chưa có tài khoản.
        if (await db.Accounts.AnyAsync(x => x.CustomerId == customerId, ct))
            return null;

        // 3. Phát hành mã gắn với mã khách và số điện thoại đã chuẩn hóa.
        return activation.Issue(customerId, AccountPhone.Normalize(profile.Phone));
    }

    // Kiểm tra mã kích hoạt và liên kết tài khoản mới với hồ sơ khách hàng.
    public async Task<AccountChange> RegisterAsync(string phone, string password, string token, CancellationToken ct)
    {
        // 1. Tìm hồ sơ khách theo số điện thoại; hồ sơ phải còn hoạt động và mã phải khớp hồ sơ, số điện thoại.
        var profile = await customers.FindForRegistrationByPhoneAsync(phone, ct);
        if (profile is null || !profile.IsActive || !activation.Matches(token, profile.Id, phone))
            return new(AccountChangeStatus.Invalid);

        // 2. Tạo tài khoản (băm mật khẩu và lưu).
        return await InsertAsync(new Account { LoginPhone = phone, CustomerId = profile.Id }, password, ct);
    }

    // Phát hành mã đặt lại mật khẩu cho khách đã có tài khoản đang bật; trả null nếu không đủ điều kiện.
    public async Task<string?> IssuePasswordResetAsync(long customerId, ClaimsPrincipal actor, CancellationToken ct)
    {
        // 1. Khách phải có tài khoản đang bật.
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);
        if (account is null || !account.IsEnabled)
            return null;

        // 2. Hồ sơ khách phải còn hoạt động.
        var profile = await customers.GetCustomerForAuthAsync(customerId, ct);
        if (profile is null || !profile.IsActive)
            return null;

        // 3. Người cấp mã có thể tự đặt mật khẩu mới, nên ghi lại ai đã cấp.
        logger.LogInformation("Password reset code for account {AccountId} issued by account {ActorAccountId}.",
            account.Id, actor.GetAccountId());

        // 4. Mã gắn với TokenVersion hiện tại: đặt lại xong thì TokenVersion tăng, mã cũ hết hiệu lực.
        return passwordResets.Issue(account.Id, account.LoginPhone, account.TokenVersion);
    }

    // Đặt mật khẩu mới bằng mã còn hiệu lực, gỡ khóa tạm và thu hồi mọi phiên cũ của khách.
    public async Task<AccountChangeStatus> ResetCustomerPasswordAsync(string phone, string password, string token, CancellationToken ct)
    {
        // 1. Tìm tài khoản khách theo số đăng nhập; tài khoản phải đang bật.
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.LoginPhone == phone && x.CustomerId != null, ct);
        if (account is null || !account.IsEnabled || account.CustomerId is null)
            return AccountChangeStatus.Invalid;

        // 2. Mã phải khớp tài khoản, số điện thoại và TokenVersion hiện tại.
        if (!passwordResets.Matches(token, account.Id, phone, account.TokenVersion))
            return AccountChangeStatus.Invalid;

        // 3. Hồ sơ khách phải còn hoạt động.
        var profile = await customers.GetCustomerForAuthAsync(account.CustomerId.Value, ct);
        if (profile is null || !profile.IsActive)
            return AccountChangeStatus.Invalid;

        // 4. Đổi mật khẩu, gỡ khóa tạm, đếm lại số lần sai và tăng TokenVersion để thu hồi mọi JWT cũ.
        account.PasswordHash = passwords.HashPassword(account, password);
        account.LockedUntilUtc = null;
        account.FailedLoginCount = 0;
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        // 5. Lưu. TokenVersion là concurrency token: nếu yêu cầu khác vừa đổi nó thì EF báo xung đột.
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
        // 1. Phiên đăng nhập (JWT) phải còn hợp lệ.
        var accountId = actor.GetAccountId();
        if (accountId is null || !await sessions.ValidateAsync(actor, ct))
            return AccountChangeStatus.Forbidden;

        // 2. Tài khoản phải còn bật.
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == accountId.Value && x.IsEnabled, ct);
        if (account is null)
            return AccountChangeStatus.Forbidden;

        // 3. Kiểm tra mật khẩu hiện tại. Sai thì tính vào bộ đếm sai,
        //    để người cầm token bị lộ không dùng chức năng này để dò mật khẩu.
        var verified = passwords.VerifyHashedPassword(account, account.PasswordHash, currentPassword);
        if (verified == PasswordVerificationResult.Failed)
        {
            await sessions.RecordFailedLoginAsync(account, ct);
            return AccountChangeStatus.Invalid;
        }

        // 4. Mật khẩu mới phải khác mật khẩu cũ.
        if (currentPassword == newPassword)
            return AccountChangeStatus.Invalid;

        // 5. Đổi mật khẩu và tăng TokenVersion để thu hồi các token cũ.
        account.PasswordHash = passwords.HashPassword(account, newPassword);
        account.FailedLoginCount = 0;
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        // 6. Lưu và xử lý xung đột phiên bản.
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
        // 1. Mở giao dịch rồi kiểm tra lại quyền người thao tác.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await CanActAsync(actor, ct))
            return new(AccountChangeStatus.Forbidden);

        // 2. Đọc hồ sơ nhân viên đích; người thao tác phải quản lý được vai trò đó, và hồ sơ phải còn hoạt động.
        var profile = await staff.GetStaffForAuthAsync(staffId, ct);
        if (profile is null)
            return new(AccountChangeStatus.Missing);
        if (!StaffAccountAdministration.CanManageRole(GetRole(actor), profile.Role))
            return new(AccountChangeStatus.Forbidden);
        if (!profile.IsActive)
            return new(AccountChangeStatus.Conflict);

        // 3. Số điện thoại hồ sơ là số đăng nhập (D-17); chuẩn hóa và kiểm tra độ dài cột.
        var phone = AccountPhone.Normalize(profile.Phone);
        if (phone.Length == 0 || phone.Length > 30)
            return new(AccountChangeStatus.Invalid);

        // 4. Lưu tài khoản; chỉ xác nhận giao dịch khi thành công.
        var result = await InsertAsync(new Account { LoginPhone = phone, StaffId = staffId }, password, ct);
        if (result.Status == AccountChangeStatus.Success)
            await transaction.CommitAsync(ct);
        return result;
    }

    // Đổi mật khẩu hoặc bật/tắt đăng nhập của tài khoản nhân viên.
    public async Task<AccountChangeStatus> UpdateStaffAsync(
        long staffId, string? password, bool? isEnabled, ClaimsPrincipal actor, CancellationToken ct)
    {
        // 1. Mở giao dịch rồi kiểm tra lại quyền người thao tác.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await CanActAsync(actor, ct))
            return AccountChangeStatus.Forbidden;

        // 2. Đọc hồ sơ đích và kiểm tra phạm vi quản lý; chỉ bật lại tài khoản của hồ sơ còn hoạt động.
        var profile = await staff.GetStaffForAuthAsync(staffId, ct);
        if (profile is null)
            return AccountChangeStatus.Missing;
        if (!StaffAccountAdministration.CanManageRole(GetRole(actor), profile.Role))
            return AccountChangeStatus.Forbidden;
        if (isEnabled == true && !profile.IsActive)
            return AccountChangeStatus.Conflict;

        // 3. Đọc tài khoản đích.
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.StaffId == staffId, ct);
        if (account is null)
            return AccountChangeStatus.Missing;

        // 4. Tắt tài khoản admin: phải còn ít nhất một admin khác đăng nhập được.
        var disablingActiveAdmin = isEnabled == false && profile.Role == AccountRoles.Admin && profile.IsActive;
        if (disablingActiveAdmin && !await CanDeactivateAdminAsync(staffId, transaction.GetDbTransaction(), ct))
            return AccountChangeStatus.Conflict;

        // 5. Áp dụng thay đổi.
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

        // 6. Tăng TokenVersion để thu hồi các phiên cũ.
        account.TokenVersion++;
        account.UpdatedAt = DateTimeOffset.UtcNow;

        // 7. Lưu, xử lý xung đột đồng thời và xác nhận giao dịch.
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

    // Trả true nếu được phép vô hiệu hóa tài khoản admin `staffId` mà hệ thống vẫn còn admin đăng nhập được.
    public async Task<bool> CanDeactivateAdminAsync(long staffId, DbTransaction transaction, CancellationToken ct)
    {
        // 1. Khóa tài khoản của mọi admin đang hoạt động trong giao dịch của bên gọi (D-28). Yêu cầu vô hiệu hóa
        //    admin khác phải chờ ở đây, nên các bước sau đọc được kết quả của yêu cầu đến trước.
        await LockAccountsAsync(await staff.GetActiveAdminIdsAsync(ct), transaction, ct);

        // 2. "Admin đăng nhập được" = hồ sơ admin đang hoạt động + tài khoản đang bật + không bị khóa tạm.
        var now = DateTimeOffset.UtcNow;
        var activeAdmins = await staff.GetActiveAdminIdsAsync(ct);
        var enabledAdmins = db.Accounts.Where(x => x.StaffId.HasValue && activeAdmins.Contains(x.StaffId.Value)
            && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now));

        // 3. Người bị vô hiệu hóa vốn không đăng nhập được thì không làm giảm số admin: cho phép.
        var targetCanLogIn = await enabledAdmins.AnyAsync(x => x.StaffId == staffId, ct);
        if (!targetCanLogIn)
            return true;

        // 4. Ngược lại, chỉ cho phép khi còn admin khác đăng nhập được.
        return await enabledAdmins.AnyAsync(x => x.StaffId != staffId, ct);
    }

    // Khóa hàng tài khoản của các nhân viên theo mã tăng dần, giữ đến khi giao dịch của bên gọi kết thúc.
    private static async Task LockAccountsAsync(long[] staffIds, DbTransaction transaction, CancellationToken ct)
    {
        if (transaction is not NpgsqlTransaction { Connection: NpgsqlConnection connection } active)
            throw new ArgumentException("An active PostgreSQL transaction is required.", nameof(transaction));

        await using var command = new NpgsqlCommand(
            "SELECT id FROM petspa_auth.accounts WHERE staff_id = ANY($1) ORDER BY id FOR UPDATE", connection, active);
        command.Parameters.Add(new NpgsqlParameter { Value = staffIds });
        await command.ExecuteNonQueryAsync(ct);
    }

    // Kiểm tra lại quyền quản lý tài khoản: vai trò trong token và phiên đăng nhập còn hợp lệ.
    public async Task<bool> CanActAsync(ClaimsPrincipal actor, CancellationToken ct)
    {
        if (!actor.CanManageStaff())
            return false;
        return await sessions.ValidateAsync(actor, ct);
    }

    // Đọc vai trò của người thao tác từ JWT.
    private static string? GetRole(ClaimsPrincipal actor) => actor.FindFirst(AuthClaimTypes.Role)?.Value;

    // Băm mật khẩu, lưu tài khoản và trả xung đột nếu vi phạm ràng buộc duy nhất.
    private async Task<AccountChange> InsertAsync(Account account, string password, CancellationToken ct)
    {
        // 1. Băm mật khẩu trước khi đưa tài khoản vào DbContext (không bao giờ lưu mật khẩu gốc).
        account.PasswordHash = passwords.HashPassword(account, password);
        db.Accounts.Add(account);

        // 2. Lưu; trùng số đăng nhập hoặc hồ sơ đã có tài khoản thì PostgreSQL báo lỗi unique.
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Gỡ tài khoản lỗi khỏi DbContext để lần lưu sau không gửi lại nó.
            db.Entry(account).State = EntityState.Detached;
            return new(AccountChangeStatus.Conflict);
        }

        return new(AccountChangeStatus.Success, account.CustomerId ?? account.StaffId);
    }
}

internal enum AccountChangeStatus { Success, Invalid, Missing, Conflict, Forbidden }

internal sealed record AccountChange(AccountChangeStatus Status, long? ProfileId = null);
