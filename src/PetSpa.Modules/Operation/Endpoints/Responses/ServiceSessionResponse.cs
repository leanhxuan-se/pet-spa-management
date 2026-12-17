// Định nghĩa dữ liệu phiên dịch vụ trả về cho bên gọi.
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record ServiceSessionResponse(
        long Id,
        long BookingDetailId,
        long RoomId,
        string RoomName,
        ServiceSessionStatus Status,
        DateTime? ExpectedStartAt,
        DateTime? ExpectedFinishAt,
        DateTime? StartedAt,
        DateTime? FinishedAt,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        IReadOnlyList<long> AssignedStaffIds,
        SessionIncidentResponse? Incident = null,
        SessionCareResponse? Care = null
    );

    // Sự cố đã dừng phiên (D-24); null khi phiên không bị dừng.
    internal record SessionIncidentResponse(string Reason, DateTime InterruptedAt, long? ReportedByAccountId);
}
