// Triển khai các thao tác đọc và ghi hồ sơ thú cưng qua EF Core.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Domain.Entities;
using PetSpa.Modules.Customer.Domain.Enums;

namespace PetSpa.Modules.Customer.Infrastructure.Persistence.Repositories;

internal sealed class PetRepository(CustomerDbContext db) : IPetRepository
{
    // Đọc thú cưng theo mã, không theo dõi thay đổi.
    public Task<Pet?> GetByIdAsync(long id, CancellationToken ct)
        => db.Pets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    // Đọc thú cưng của khách theo mã tăng dần; trả null nếu không có khách.
    public Task<List<Pet>?> GetByCustomerAsync(long customerId, CancellationToken ct)
        => db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => c.Pets.OrderBy(p => p.Id).ToList())
            .SingleOrDefaultAsync(ct);

    // Đọc trạng thái chủ nuôi; trả null nếu không có khách.
    public Task<CustomerStatus?> GetCustomerStatusAsync(long customerId, CancellationToken ct)
        => db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => (CustomerStatus?)c.Status)
            .SingleOrDefaultAsync(ct);

    // Tải thú cưng (có theo dõi thay đổi) để cập nhật.
    public Task<Pet?> GetTrackedAsync(long id, CancellationToken ct) => db.Pets.SingleOrDefaultAsync(p => p.Id == id, ct);

    // Đánh dấu hồ sơ mới để thêm khi lưu.
    public void Add(Pet pet) => db.Pets.Add(pet);

    // Lưu các thay đổi đang theo dõi.
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
