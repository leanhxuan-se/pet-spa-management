// Định nghĩa dữ liệu phân công nhân viên trả về cho bên gọi.
namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record StaffAssignmentResponse(
        long Id,
        long ServiceSessionId,
        long StaffId,
        string StaffName,
        bool IsActive,
        DateTime AssignedAt,
        DateTime? RevokedAt,
        long? ReplacedByAssignmentId,
        long? NotificationId
    );
}
