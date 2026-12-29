// Định nghĩa dữ liệu gửi lên khi tạo tùy chọn dịch vụ; mã dịch vụ lấy từ đường dẫn.
using System.Text.Json.Serialization;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal sealed record CreateServiceOptionRequest(
    [property: JsonRequired] Species Species,
    decimal? MinWeight,
    decimal? MaxWeight,
    int DurationMinutes,
    [property: JsonRequired] decimal UnitPrice,
    ResourceStatus Status = ResourceStatus.ACTIVE);
