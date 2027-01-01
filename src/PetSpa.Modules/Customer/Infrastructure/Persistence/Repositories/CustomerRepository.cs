// Triển khai các thao tác đọc và ghi hồ sơ khách hàng qua EF Core.
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.Modules.Customer.Infrastructure.Persistence.Configurations;
using PetSpa.SharedKernel.Http;
using CustomerTable = PetSpa.Modules.Customer.Domain.Entities.Customer;

namespace PetSpa.Modules.Customer.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository(CustomerDbContext db) : ICustomerRepository
{
    // Mở giao dịch ghi cho hồ sơ khách hàng.
    public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) => db.Database.BeginTransactionAsync(ct);

    // Đọc một trang khách ACTIVE theo mã tăng dần; đọc thêm một người để biết còn trang sau.
    public Task<List<CustomerResponse>> GetPageAsync(string? name, string? phoneDigits, PageWindow window, CancellationToken ct)
    {
        // 1. Bắt đầu từ truy vấn "mọi khách ACTIVE". IQueryable chỉ là câu truy vấn, chưa chạy xuống DB.
        var query = db.Customers.AsNoTracking().Where(x => x.Status == CustomerStatus.ACTIVE);

        // 2. Có từ khóa thì thêm điều kiện. Mẫu ILIKE "%từ khóa%" = chứa từ khóa, không phân biệt hoa thường.
        if (name is not null)
        {
            var namePattern = "%" + EscapeLikePattern(name) + "%";
            if (phoneDigits is not null)
                query = query.Where(x => x.Phone.Contains(phoneDigits) || EF.Functions.ILike(x.FullName, namePattern, "\\"));
            else
                query = query.Where(x => EF.Functions.ILike(x.FullName, namePattern, "\\"));
        }

        // 3. Sắp theo mã, lấy đúng một trang rồi mới chạy truy vấn (ToListAsync).
        return query
            .OrderBy(x => x.Id)
            .Skip(window.Skip).Take(window.Take)
            .ProjectToType<CustomerResponse>()
            .ToListAsync(ct);
    }

    // Đọc khách hàng theo mã.
    public Task<CustomerResponse?> GetByIdAsync(long id, CancellationToken ct)
        => db.Customers.AsNoTracking()
            .Where(x => x.Id == id)
            .ProjectToType<CustomerResponse>()
            .FirstOrDefaultAsync(ct);

    // Tải khách hàng kèm thú cưng (có theo dõi thay đổi) để cập nhật.
    public Task<CustomerTable?> GetTrackedAsync(long id, CancellationToken ct)
        => db.Customers.Include(x => x.Pets).SingleOrDefaultAsync(x => x.Id == id, ct);

    // Đánh dấu hồ sơ mới để thêm khi lưu.
    public void Add(CustomerTable customer) => db.Customers.Add(customer);

    // Lưu hồ sơ và báo lỗi trùng thông tin liên hệ.
    public async Task<CustomerSaveResult> SaveAsync(CustomerTable customer, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return CustomerSaveResult.Saved;
        }
        catch (DbUpdateException ex) when (FindDuplicate(ex) is { } duplicate)
        {
            // Gỡ hồ sơ lỗi khỏi DbContext để lần lưu sau không gửi lại nó.
            db.Entry(customer).State = EntityState.Detached;
            return duplicate;
        }
    }

    // Cho biết trường bị trùng khi lỗi lưu là vi phạm chỉ mục unique của số điện thoại hoặc email; lỗi khác trả null.
    private static CustomerSaveResult? FindDuplicate(DbUpdateException ex)
    {
        if (ex.InnerException is not PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
            return null;

        return postgres.ConstraintName switch
        {
            CustomerConfiguration.UniquePhoneIndex => CustomerSaveResult.DuplicatePhone,
            CustomerConfiguration.UniqueEmailIndex => CustomerSaveResult.DuplicateEmail,
            _ => null
        };
    }

    // Trong mẫu LIKE, '%' và '_' là ký tự đại diện. Thêm '\' trước chúng (và trước chính '\')
    // để khách gõ "50%" thì tìm đúng chuỗi "50%" chứ không phải "50 + bất kỳ".
    private static string EscapeLikePattern(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
