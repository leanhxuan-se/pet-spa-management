// Khai báo các thao tác truy vấn và ghi dữ liệu dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Application.Abstractions;

internal interface IServiceRepository
{
    // Đọc danh sách dịch vụ.
    Task<IReadOnlyList<Service>> ListAsync(
        long? categoryId, string? keyword, CancellationToken ct, bool activeOnly = false, PageWindow? window = null);
    // Đọc dịch vụ theo mã và trả kết quả tìm thấy.
    Task<Service?> GetByIdAsync(long id, CancellationToken ct);
    // Kiểm tra tên đã tồn tại.
    Task<bool> NameExistsAsync(long categoryId, string name, long? exceptId, CancellationToken ct);
    // Đưa bản ghi mới vào danh sách chờ lưu.
    void Add(Service service);
    // Thử lưu thay đổi vào cơ sở dữ liệu.
    Task<bool> TrySaveChangesAsync(CancellationToken ct);
    // Lưu thay đổi vào cơ sở dữ liệu.
    Task SaveChangesAsync(CancellationToken ct);
}
