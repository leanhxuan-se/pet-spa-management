// Định nghĩa dữ liệu dịch vụ trả về cho bên gọi.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Application.Dtos;

public record ServiceDto(long Id, long CategoryId, string ServiceName, string? Description, ResourceStatus Status);
