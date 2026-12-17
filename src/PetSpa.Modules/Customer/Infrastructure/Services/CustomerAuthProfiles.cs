// Xử lý truy vấn hồ sơ khách hàng để đăng ký và xác thực tài khoản.
using Microsoft.EntityFrameworkCore;
using CustomerRecord = PetSpa.Modules.Customer.Domain.Entities.Customer;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Infrastructure.Persistence;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Customer.Infrastructure.Services;

internal sealed class CustomerAuthProfiles(CustomerDbContext db) : ICustomerAuthProfiles
{
    // Tra hồ sơ khách hàng bằng số điện thoại đã chuẩn hóa khi đăng ký.
    public async Task<AccountProfile?> FindForRegistrationByPhoneAsync(string normalizedPhone, CancellationToken ct)
    {
        // 1. Hồ sơ cũ có thể lưu số dạng 0xxx hoặc +84xxx, nên tìm theo cả hai dạng.
        var international = "+84" + normalizedPhone[1..];

        // 2. Chỉ cần đọc tối đa 2 hồ sơ: đủ để biết có đúng một hồ sơ khớp hay không.
        var matches = await Profiles(db.Customers
            .Where(x => x.Phone.Trim() == normalizedPhone || x.Phone.Trim() == international))
            .Take(2).ToListAsync(ct);

        // 3. Không khớp hoặc khớp nhiều hồ sơ (không biết là ai) thì không cho đăng ký.
        if (matches.Count != 1)
            return null;
        return matches[0];
    }

    // Đọc hồ sơ xác thực tương ứng với mã khách hàng.
    public Task<AccountProfile?> GetCustomerForAuthAsync(long customerId, CancellationToken ct) =>
        Profiles(db.Customers.Where(x => x.Id == customerId)).SingleOrDefaultAsync(ct);

    // Tạo truy vấn chỉ đọc để ánh xạ hồ sơ khách hàng sang hồ sơ xác thực.
    private static IQueryable<AccountProfile> Profiles(IQueryable<CustomerRecord> query) => query.AsNoTracking().Select(x =>
        new AccountProfile(x.Id, x.FullName, x.Phone, x.Status == CustomerStatus.ACTIVE, AccountRoles.Customer, x.AccessStamp));
}
