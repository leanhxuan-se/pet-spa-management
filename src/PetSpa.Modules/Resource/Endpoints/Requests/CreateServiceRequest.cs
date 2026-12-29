// Định nghĩa dữ liệu gửi lên khi tạo dịch vụ trong danh mục; mã danh mục lấy từ đường dẫn.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal sealed record CreateServiceRequest(
    string ServiceName, string? Description = null, ResourceStatus Status = ResourceStatus.ACTIVE);
