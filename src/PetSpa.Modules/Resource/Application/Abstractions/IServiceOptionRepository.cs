// Khai báo các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Application.Abstractions;

public interface IServiceOptionRepository
{
    // Đọc danh sách tùy chọn dịch vụ.
    Task<IReadOnlyList<ServiceOption>> ListAsync(
        long? serviceId, CancellationToken ct, bool activeOnly = false, Species? species = null, decimal? weight = null,
        PageWindow? window = null);
    // Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
    Task<ServiceOption?> GetByIdAsync(long id, CancellationToken ct);
    // Đưa bản ghi mới vào danh sách chờ lưu.
    void Add(ServiceOption option);
    // Lưu thay đổi vào cơ sở dữ liệu.
    Task SaveChangesAsync(CancellationToken ct);
}
