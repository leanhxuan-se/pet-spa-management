// Định nghĩa dữ liệu gửi lên khi tạo danh mục dịch vụ.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal record CreateCategoryRequest(
    string Name, string? Description = null, ResourceStatus Status = ResourceStatus.ACTIVE);
