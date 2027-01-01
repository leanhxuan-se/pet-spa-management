// Khai báo các thao tác đọc và ghi hồ sơ thú cưng mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Customer.Domain.Entities;
using PetSpa.Modules.Customer.Domain.Enums;

namespace PetSpa.Modules.Customer.Application.Abstractions;

internal interface IPetRepository
{
    // Đọc thú cưng theo mã, không theo dõi thay đổi.
    Task<Pet?> GetByIdAsync(long id, CancellationToken ct);
    // Đọc thú cưng của khách theo mã tăng dần; trả null nếu không có khách.
    Task<List<Pet>?> GetByCustomerAsync(long customerId, CancellationToken ct);
    // Đọc trạng thái chủ nuôi; trả null nếu không có khách.
    Task<CustomerStatus?> GetCustomerStatusAsync(long customerId, CancellationToken ct);
    // Tải thú cưng (có theo dõi thay đổi) để cập nhật.
    Task<Pet?> GetTrackedAsync(long id, CancellationToken ct);
    // Đánh dấu hồ sơ mới để thêm khi lưu.
    void Add(Pet pet);
    // Lưu các thay đổi đang theo dõi.
    Task SaveChangesAsync(CancellationToken ct);
}
