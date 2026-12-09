// Khai báo các trạng thái được lưu cho lịch hẹn.
namespace PetSpa.Modules.Booking.Domain.Enums;
public enum BookingStatus
{
    PENDING,
    CONFIRMED,
    COMPLETED,
    PAID,
    CANCELLED
}
