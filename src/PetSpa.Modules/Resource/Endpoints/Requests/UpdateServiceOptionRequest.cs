// Định nghĩa dữ liệu gửi lên khi cập nhật một phần tùy chọn dịch vụ; trường không gửi giữ nguyên giá trị.
using System.Text.Json.Serialization;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

internal sealed record UpdateServiceOptionRequest
{
    public Species? Species { get; init; }
    public int? DurationMinutes { get; init; }
    public decimal? UnitPrice { get; init; }
    public ResourceStatus? Status { get; init; }

    // Cận cân nặng có thể bỏ bằng null, nên ghi nhận riêng việc trường có mặt trong body.
    [JsonIgnore]
    public bool HasMinWeight { get; private init; }

    [JsonIgnore]
    public bool HasMaxWeight { get; private init; }

    public decimal? MinWeight
    {
        get;
        init { field = value; HasMinWeight = true; }
    }

    public decimal? MaxWeight
    {
        get;
        init { field = value; HasMaxWeight = true; }
    }
}
