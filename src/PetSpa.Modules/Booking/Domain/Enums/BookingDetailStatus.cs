// Khai báo các trạng thái được lưu cho chi tiết dịch vụ của lịch hẹn.
namespace PetSpa.Modules.Booking.Domain.Enums;

public enum BookingDetailStatus
{
    ASSIGNED,
    WORKING,
    COMPLETED,
    CANCELLED,
    // Dịch vụ dừng vì sự cố sau bàn giao, không tính tiền (D-24).
    INTERRUPTED
}
