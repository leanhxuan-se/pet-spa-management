// Xử lý quản lý các dịch vụ trong từng danh mục.
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Application.Services;

public class ServiceCatalogService(IServiceRepository repository, ICategoryRepository categories)
{
    private const string DuplicateName = "Tên dịch vụ đã tồn tại trong danh mục.";

    // Chuyển dữ liệu dịch vụ trong danh mục sang DTO cho tầng gọi.
    private static ServiceDto ToDto(Service service)
        => new(service.Id, service.CategoryId, service.ServiceName, service.Description, service.Status);

    // Đọc danh sách dịch vụ trong danh mục.
    public async Task<ResourceResult<IReadOnlyList<ServiceDto>>> ListAsync(
        long? categoryId, string? keyword, CancellationToken ct, bool activeOnly = false, PageWindow? window = null)
    {
        if (categoryId.HasValue && await categories.GetByIdAsync(categoryId.Value, ct) is null)
            return ResourceResult<IReadOnlyList<ServiceDto>>.NotFound("Không tìm thấy danh mục.");

        // 1. Lấy thông tin dịch vụ.
        var services = await repository.ListAsync(categoryId, keyword, ct, activeOnly, window);
        // 2. Trả kết quả xử lý.
        return ResourceResult<IReadOnlyList<ServiceDto>>.Success(services.Select(ToDto).ToList());
    }

    // Đọc dịch vụ trong danh mục theo mã và trả kết quả tìm thấy.
    public async Task<ResourceResult<ServiceDto>> GetByIdAsync(long id, CancellationToken ct)
    {
        var service = await repository.GetByIdAsync(id, ct);
        return service is null
            ? ResourceResult<ServiceDto>.NotFound("Không tìm thấy dịch vụ.")
            : ResourceResult<ServiceDto>.Success(ToDto(service));
    }

    // Tạo và lưu dịch vụ trong danh mục ở đường dẫn.
    public async Task<ResourceResult<ServiceDto>> CreateAsync(
        long categoryId, CreateServiceRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        if (await categories.GetByIdAsync(categoryId, ct) is null)
            return ResourceResult<ServiceDto>.NotFound("Không tìm thấy danh mục.");
        var serviceName = request.ServiceName.Trim();
        if (await repository.NameExistsAsync(categoryId, serviceName, null, ct))
            return ResourceResult<ServiceDto>.Conflict(DuplicateName);

        var service = new Service
        {
            CategoryId = categoryId, ServiceName = serviceName, Description = request.Description, Status = request.Status
        };
        repository.Add(service);
        if (!await repository.TrySaveChangesAsync(ct))
            return ResourceResult<ServiceDto>.Conflict(DuplicateName);
        return ResourceResult<ServiceDto>.Success(ToDto(service));
    }

    // Cập nhật các trường được gửi cho dịch vụ; trường không gửi giữ nguyên giá trị.
    public async Task<ResourceResult<ServiceDto>> UpdateAsync(
        long id, UpdateServiceRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        var service = await repository.GetByIdAsync(id, ct);
        if (service is null)
            return ResourceResult<ServiceDto>.NotFound("Không tìm thấy dịch vụ.");

        // Ghép giá trị mới với giá trị đang lưu rồi kiểm tra danh mục đích và tên trong danh mục.
        var categoryId = request.CategoryId ?? service.CategoryId;
        var serviceName = request.ServiceName?.Trim() ?? service.ServiceName;
        if (categoryId != service.CategoryId && await categories.GetByIdAsync(categoryId, ct) is null)
            return ResourceResult<ServiceDto>.NotFound("Không tìm thấy danh mục.");
        if ((categoryId != service.CategoryId || serviceName != service.ServiceName) &&
            await repository.NameExistsAsync(categoryId, serviceName, id, ct))
            return ResourceResult<ServiceDto>.Conflict(DuplicateName);

        service.CategoryId = categoryId;
        service.ServiceName = serviceName;
        if (request.HasDescription)
            service.Description = request.Description;
        if (request.Status is { } status)
            service.Status = status;
        service.UpdatedAt = DateTime.UtcNow;
        if (!await repository.TrySaveChangesAsync(ct))
            return ResourceResult<ServiceDto>.Conflict(DuplicateName);
        return ResourceResult<ServiceDto>.Success(ToDto(service));
    }

    // Yêu cầu chuyển sang không hoạt động cho dịch vụ trong danh mục.
    public async Task<ResourceResult<bool>> DeleteAsync(long id, CancellationToken ct)
    {
        // 1. Lấy thông tin dịch vụ.
        var service = await repository.GetByIdAsync(id, ct);
        if (service is null)
            return ResourceResult<bool>.NotFound("Không tìm thấy dịch vụ.");

        // 2. Chuyển dịch vụ sang trạng thái ngừng hoạt động.
        service.Status = ResourceStatus.INACTIVE;
        service.UpdatedAt = DateTime.UtcNow;
        // 3. Lưu các thay đổi.
        await repository.SaveChangesAsync(ct);
        // 4. Trả kết quả xử lý.
        return ResourceResult<bool>.Success(true);
    }
}
