// Khai báo các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Application.Abstractions;

internal interface IServiceOptionRepository
{
    // Đọc danh sách tùy chọn dịch vụ.
    Task<IReadOnlyList<ServiceOption>> ListAsync(
        long serviceId, CancellationToken ct, bool activeOnly = false, Species? species = null, decimal? weight = null);
    // Đọc mọi tùy chọn đặt được cho loài và cân nặng, kèm dịch vụ của từng tùy chọn.
    Task<IReadOnlyList<ServiceOption>> ListBookableAsync(Species species, decimal? weight, CancellationToken ct);
    // Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
    Task<ServiceOption?> GetByIdAsync(long id, CancellationToken ct);
    // Đưa bản ghi mới vào danh sách chờ lưu.
    void Add(ServiceOption option);
    // Lưu thay đổi vào cơ sở dữ liệu.
    Task SaveChangesAsync(CancellationToken ct);
}
