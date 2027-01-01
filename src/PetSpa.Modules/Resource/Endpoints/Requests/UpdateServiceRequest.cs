// Định nghĩa dữ liệu gửi lên khi cập nhật một phần dịch vụ; trường không gửi giữ nguyên giá trị.
using System.Text.Json.Serialization;
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal sealed record UpdateServiceRequest
{
    // Khóa ngoại tới danh mục: gửi khi cần chuyển dịch vụ sang danh mục khác.
    public long? CategoryId { get; init; }
    public string? ServiceName { get; init; }
    public ResourceStatus? Status { get; init; }

    [JsonIgnore]
    public bool HasDescription { get; private init; }

    public string? Description
    {
        get;
        init { field = value; HasDescription = true; }
    }
}
