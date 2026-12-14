// Khai báo các trạng thái được lưu cho phiên dịch vụ.
namespace PetSpa.Modules.Operation.Domain.Enums;

public enum ServiceSessionStatus
{
    WAITING,
    IN_PROGRESS,
    COMPLETED,
    // Chỉ còn ở dữ liệu cũ: trước D-24 quầy hủy được phiên WAITING.
    CANCELLED,
    // Dừng vì sự cố, có lý do (D-24).
    INTERRUPTED
}
