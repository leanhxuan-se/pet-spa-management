// Khai báo các trạng thái được lưu cho danh mục dịch vụ.
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Resource.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<ResourceStatus>))]
public enum ResourceStatus
{
    // Lưu dạng chuỗi trong database, nên giá trị số chỉ dùng trong bộ nhớ.
    ACTIVE = 0,
    INACTIVE = 1
}
