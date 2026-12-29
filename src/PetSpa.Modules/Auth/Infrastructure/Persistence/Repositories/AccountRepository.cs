// Triển khai các thao tác đọc và ghi tài khoản đăng nhập qua EF Core.
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PetSpa.Modules.Auth.Application.Abstractions;
using PetSpa.Modules.Auth.Domain.Entities;

namespace PetSpa.Modules.Auth.Infrastructure.Persistence.Repositories;

internal sealed class AccountRepository(AuthDbContext db) : IAccountRepository
{
    // Mở giao dịch ghi cho tài khoản.
    public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) => db.Database.BeginTransactionAsync(ct);

    // Đọc tài khoản theo số đăng nhập, không theo dõi thay đổi.
    public Task<Account?> GetByPhoneAsync(string phone, CancellationToken ct)
        => db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.LoginPhone == phone, ct);

    // Đọc tài khoản theo mã, không theo dõi thay đổi.
    public Task<Account?> GetByIdAsync(long id, CancellationToken ct)
        => db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    // Đọc tài khoản của khách hàng, không theo dõi thay đổi.
    public Task<Account?> GetByCustomerAsync(long customerId, CancellationToken ct)
        => db.Accounts.AsNoTracking().SingleOrDefaultAsync(x => x.CustomerId == customerId, ct);

    // Khách hàng đã có tài khoản hay chưa.
    public Task<bool> ExistsForCustomerAsync(long customerId, CancellationToken ct)
        => db.Accounts.AnyAsync(x => x.CustomerId == customerId, ct);

    // Tải tài khoản khách hàng theo số đăng nhập (có theo dõi thay đổi) để cập nhật.
    public Task<Account?> GetTrackedCustomerByPhoneAsync(string phone, CancellationToken ct)
        => db.Accounts.SingleOrDefaultAsync(x => x.LoginPhone == phone && x.CustomerId != null, ct);

    // Tải tài khoản đang bật theo mã (có theo dõi thay đổi) để cập nhật.
    public Task<Account?> GetTrackedEnabledAsync(long id, CancellationToken ct)
        => db.Accounts.SingleOrDefaultAsync(x => x.Id == id && x.IsEnabled, ct);

    // Tải tài khoản nhân viên (có theo dõi thay đổi) để cập nhật.
    public Task<Account?> GetTrackedByStaffAsync(long staffId, CancellationToken ct)
        => db.Accounts.SingleOrDefaultAsync(x => x.StaffId == staffId, ct);

    // Ghi lần đăng nhập và đặt lại bộ đếm sai bằng một câu UPDATE có điều kiện.
    // Điều kiện WHERE bảo đảm tài khoản chưa bị đổi (mật khẩu, TokenVersion, bật/tắt, khóa) từ lúc đọc;
    // nếu đã bị đổi thì không có dòng nào được cập nhật.
    public async Task<bool> TryRecordLoginAsync(Account account, string? newPasswordHash, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var updated = await db.Accounts
            .Where(x => x.Id == account.Id && x.TokenVersion == account.TokenVersion && x.PasswordHash == account.PasswordHash
                && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set =>
            {
                // LastLoginAt chỉ tiến lên, không lùi khi hai lần đăng nhập ghi lệch thứ tự.
                set.SetProperty(x => x.LastLoginAt, x => x.LastLoginAt == null || x.LastLoginAt < now ? now : x.LastLoginAt)
                    .SetProperty(x => x.FailedLoginCount, 0);
                if (newPasswordHash is not null)
                    set.SetProperty(x => x.PasswordHash, newPasswordHash).SetProperty(x => x.UpdatedAt, now);
            }, ct);
        return updated > 0;
    }

    // Tăng số lần sai trong một câu UPDATE nguyên tử; đủ `maxAttempts` thì khóa tạm và đếm lại từ 0.
    // Tài khoản đang bị khóa tạm thì không đếm thêm.
    public Task RecordFailedLoginAsync(
        long id, int maxAttempts, DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct)
    {
        DateTimeOffset? lockValue = lockedUntil;
        return db.Accounts
            .Where(x => x.Id == id && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.LockedUntilUtc, x => x.FailedLoginCount + 1 >= maxAttempts ? lockValue : x.LockedUntilUtc)
                .SetProperty(x => x.FailedLoginCount, x => x.FailedLoginCount + 1 >= maxAttempts ? 0 : x.FailedLoginCount + 1), ct);
    }

    // Tăng TokenVersion nếu nó vẫn bằng `version`; trả false nếu đã bị đổi.
    public async Task<bool> TryRevokeTokensAsync(long id, long version, CancellationToken ct)
    {
        var updated = await db.Accounts
            .Where(x => x.Id == id && x.TokenVersion == version)
            .ExecuteUpdateAsync(set => set
                .SetProperty(x => x.TokenVersion, x => x.TokenVersion + 1)
                .SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), ct);
        return updated == 1;
    }

    // Khóa hàng tài khoản của các nhân viên theo mã tăng dần, giữ đến khi giao dịch của bên gọi kết thúc.
    public async Task LockByStaffAsync(long[] staffIds, DbTransaction transaction, CancellationToken ct)
    {
        if (transaction is not NpgsqlTransaction { Connection: NpgsqlConnection connection } active)
            throw new ArgumentException("An active PostgreSQL transaction is required.", nameof(transaction));

        await using var command = new NpgsqlCommand(
            "SELECT id FROM petspa_auth.accounts WHERE staff_id = ANY($1) ORDER BY id FOR UPDATE", connection, active);
        command.Parameters.Add(new NpgsqlParameter { Value = staffIds });
        await command.ExecuteNonQueryAsync(ct);
    }

    // Trong các nhân viên cho trước, lấy mã của những người có tài khoản đang bật và không bị khóa tạm.
    public Task<List<long>> GetStaffIdsAbleToLogInAsync(long[] staffIds, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return db.Accounts.AsNoTracking()
            .Where(x => x.StaffId.HasValue && staffIds.Contains(x.StaffId.Value)
                && x.IsEnabled && (x.LockedUntilUtc == null || x.LockedUntilUtc <= now))
            .Select(x => x.StaffId!.Value)
            .ToListAsync(ct);
    }

    // Thêm tài khoản mới; trùng số đăng nhập hoặc hồ sơ đã có tài khoản thì PostgreSQL báo lỗi unique.
    public async Task<bool> TryInsertAsync(Account account, CancellationToken ct)
    {
        db.Accounts.Add(account);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Gỡ tài khoản lỗi khỏi DbContext để lần lưu sau không gửi lại nó.
            db.Entry(account).State = EntityState.Detached;
            return false;
        }
    }

    // Lưu tài khoản đang theo dõi. TokenVersion là concurrency token: nếu yêu cầu khác vừa đổi nó thì EF báo xung đột.
    public async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
