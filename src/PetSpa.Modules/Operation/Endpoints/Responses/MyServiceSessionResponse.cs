// Định nghĩa dữ liệu trả về cho phiên dịch vụ có phân công còn hiệu lực của nhân viên.
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record MyServiceSessionResponse(
        long AssignmentId,
        DateTime AssignedAt,
        long ServiceSessionId,
        long BookingDetailId,
        long RoomId,
        string RoomName,
        ServiceSessionStatus Status,
        DateTime? ExpectedStartAt,
        DateTime? ExpectedFinishAt,
        DateTime? StartedAt,
        DateTime? FinishedAt,
        SessionCareResponse? Care = null
    );
}
