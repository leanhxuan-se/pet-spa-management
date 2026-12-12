// Cập nhật số đăng nhập theo số điện thoại hồ sơ trong giao dịch của module gọi (D-17).
using System.Data.Common;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Auth.Infrastructure.Persistence;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Auth.Infrastructure.Services;

internal sealed class AccountLoginPhones : IAccountLoginPhones
{
    public Task<bool> TryChangeForCustomerAsync(long customerId, string phone, DbTransaction transaction, CancellationToken ct)
        => TryChangeAsync(account => account.CustomerId == customerId, phone, transaction, ct);

    public Task<bool> TryChangeForStaffAsync(long staffId, string phone, DbTransaction transaction, CancellationToken ct)
        => TryChangeAsync(account => account.StaffId == staffId, phone, transaction, ct);

    // Hồ sơ chưa có tài khoản thì không có dòng nào để sửa và vẫn coi là thành công.
    // Phiên đang dùng không bị thu hồi vì mật khẩu và quyền không đổi.
    private static async Task<bool> TryChangeAsync(
        Expression<Func<Account, bool>> owner, string phone, DbTransaction transaction, CancellationToken ct)
    {
        if (transaction is not NpgsqlTransaction { Connection: NpgsqlConnection connection })
            throw new ArgumentException("An active PostgreSQL transaction is required.", nameof(transaction));

        var options = new DbContextOptionsBuilder<AuthDbContext>().UseNpgsql(connection).Options;
        await using var db = new AuthDbContext(options);
        await using var enlisted = await db.Database.UseTransactionAsync(transaction, ct);
        try
        {
            await db.Accounts.Where(owner).Where(account => account.LoginPhone != phone)
                .ExecuteUpdateAsync(set => set.SetProperty(account => account.LoginPhone, phone)
                    .SetProperty(account => account.UpdatedAt, DateTimeOffset.UtcNow), ct);
            return true;
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }
    }
}
