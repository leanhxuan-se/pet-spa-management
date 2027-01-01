// Biểu diễn lỗi khi chi tiết lịch hẹn đã được tham chiếu và không thể xóa.
namespace PetSpa.Modules.Booking.Domain.Exceptions;

internal sealed class BookingDetailInUseException(Exception cause)
    : Exception("Không thể bỏ dòng dịch vụ đã có phiên thực hiện.", cause)
{
}
