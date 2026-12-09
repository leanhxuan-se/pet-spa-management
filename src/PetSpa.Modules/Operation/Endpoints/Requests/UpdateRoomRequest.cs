// Định nghĩa dữ liệu gửi lên khi cập nhật một phần phòng dịch vụ; trường không gửi giữ nguyên.
using System.Text.Json.Serialization;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateRoomRequest(
        string? RoomName,
        string? RoomType,
        RoomStatus? Status
        )
    {
        // Có ít nhất một trường cần sửa.
        [JsonIgnore]
        public bool HasChanges => RoomName is not null || RoomType is not null || Status is not null;
    }
}
