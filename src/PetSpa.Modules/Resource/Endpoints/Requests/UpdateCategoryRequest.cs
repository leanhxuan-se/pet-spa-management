// Định nghĩa dữ liệu gửi lên khi cập nhật danh mục dịch vụ.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

public record UpdateCategoryRequest(
    string Name, string? Description = null, ResourceStatus Status = ResourceStatus.ACTIVE);
