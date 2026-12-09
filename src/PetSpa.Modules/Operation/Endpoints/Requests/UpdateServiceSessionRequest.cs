// Định nghĩa body của PATCH /api/service-sessions/{id}: trường không gửi giữ nguyên giá trị.
// Gửi phòng/giờ dự kiến để điều phối phiên WAITING (lễ tân, quản lý), hoặc gửi status để bắt đầu (IN_PROGRESS) hay hoàn tất (COMPLETED).
using System.Text.Json.Serialization;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateServiceSessionRequest(
        long? RoomId = null,
        DateTime? ExpectedStartAt = null,
        DateTime? ExpectedFinishAt = null,
        ServiceSessionStatus? Status = null
    )
    {
        // Có ít nhất một trường điều phối phòng hoặc giờ.
        [JsonIgnore]
        public bool HasPlan => RoomId is not null || ExpectedStartAt is not null || ExpectedFinishAt is not null;
    }
}
