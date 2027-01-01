// Định nghĩa dữ liệu danh mục dịch vụ trả về cho bên gọi.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Responses;

internal record CategoryResponse(long Id, string Name, string? Description, ResourceStatus Status);
