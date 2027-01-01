// Xử lý tra cứu, tạo, sửa và ngừng sử dụng danh mục dịch vụ.
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Application.Services;

internal class CategoryService(ICategoryRepository repository)
{
    // Chuyển dữ liệu danh mục dịch vụ sang DTO cho tầng gọi.
    private static CategoryDto ToDto(Category category)
        => new(category.Id, category.Name, category.Description, category.Status);

    // Đọc danh sách danh mục dịch vụ.
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CancellationToken ct, PageWindow? window = null)
    {
        var categories = await repository.ListAsync(ct, window);
        return categories.Select(ToDto).ToList();
    }

    // Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
    public async Task<Result<CategoryDto>> GetByIdAsync(long id, CancellationToken ct)
    {
        var category = await repository.GetByIdAsync(id, ct);
        if (category is null)
            return Result<CategoryDto>.NotFound("Không tìm thấy danh mục.");
        return Result<CategoryDto>.Success(ToDto(category));
    }

    // Tạo và lưu danh mục dịch vụ.
    public async Task<Result<CategoryDto>> CreateAsync(
        string name, string? description, ResourceStatus status, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        // 1. Kiểm tra tên đã tồn tại.
        var trimmedName = name.Trim();
        if (await repository.NameExistsAsync(trimmedName, null, ct))
            return Result<CategoryDto>.Conflict("Tên danh mục đã tồn tại.");

        // 2. Tạo danh mục mới và thêm vào DbContext.
        var category = new Category { Name = trimmedName, Description = description, Status = status };
        repository.Add(category);

        // 3. Lưu. Lưu thất bại do trùng tên (một yêu cầu khác vừa tạo cùng tên) thì báo xung đột.
        if (!await repository.TrySaveChangesAsync(ct))
            return Result<CategoryDto>.Conflict("Tên danh mục đã tồn tại.");

        return Result<CategoryDto>.Success(ToDto(category));
    }

    // Cập nhật các trường được gửi cho danh mục dịch vụ; trường không gửi giữ nguyên giá trị.
    public async Task<Result<CategoryDto>> UpdateAsync(
        long id, UpdateCategoryRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        // 1. Đọc danh mục.
        var category = await repository.GetByIdAsync(id, ct);
        if (category is null)
            return Result<CategoryDto>.NotFound("Không tìm thấy danh mục.");

        // 2. Có gửi tên mới thì tên đó không được trùng danh mục khác.
        var name = request.Name?.Trim();
        if (name is not null && await repository.NameExistsAsync(name, id, ct))
            return Result<CategoryDto>.Conflict("Tên danh mục đã tồn tại.");

        // 3. Áp dụng các trường được gửi.
        if (name is not null)
            category.Name = name;
        if (request.HasDescription)
            category.Description = request.Description;
        if (request.Status.HasValue)
            category.Status = request.Status.Value;
        category.UpdatedAt = DateTime.UtcNow;

        // 4. Lưu.
        if (!await repository.TrySaveChangesAsync(ct))
            return Result<CategoryDto>.Conflict("Tên danh mục đã tồn tại.");

        return Result<CategoryDto>.Success(ToDto(category));
    }

    // Yêu cầu chuyển sang không hoạt động cho danh mục dịch vụ.
    public async Task<Result<bool>> DeleteAsync(long id, CancellationToken ct)
    {
        // 1. Lấy thông tin danh mục.
        var category = await repository.GetByIdAsync(id, ct);
        if (category is null)
            return Result<bool>.NotFound("Không tìm thấy danh mục.");

        // 2. Chuyển danh mục sang trạng thái ngừng hoạt động.
        category.Status = ResourceStatus.INACTIVE;
        category.UpdatedAt = DateTime.UtcNow;
        // 3. Lưu thay đổi và xử lý trường hợp không thể lưu.
        if (!await repository.TrySaveChangesAsync(ct))
            return Result<bool>.Conflict("Không thể lưu thay đổi danh mục.");

        return Result<bool>.Success(true);
    }
}
