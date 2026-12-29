// Định nghĩa dữ liệu gửi lên khi cập nhật một phần danh mục dịch vụ; trường không gửi giữ nguyên giá trị.
using System.Text.Json.Serialization;
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal sealed record UpdateCategoryRequest
{
    public string? Name { get; init; }
    public ResourceStatus? Status { get; init; }

    // Mô tả có thể xóa bằng null, nên ghi nhận riêng việc trường có mặt trong body.
    [JsonIgnore]
    public bool HasDescription { get; private init; }

    public string? Description
    {
        get;
        init { field = value; HasDescription = true; }
    }
}
