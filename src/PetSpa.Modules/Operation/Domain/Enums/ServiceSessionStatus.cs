// Khai báo các trạng thái được lưu cho phiên dịch vụ.
namespace PetSpa.Modules.Operation.Domain.Enums;

public enum ServiceSessionStatus
{
    WAITING,
    IN_PROGRESS,
    COMPLETED,
    CANCELLED
}
