// Định nghĩa kết quả nghiệp vụ lịch hẹn và các trạng thái trả về.
namespace PetSpa.Modules.Booking.Application.Dtos;

public enum BookingResultStatus { Success, NotFound, ValidationFailed, Conflict, Forbidden }

public sealed record BookingResult<T>(
    BookingResultStatus Status, T? Value = default, string? Message = null,
    IDictionary<string, string[]>? Errors = null)
{
    // Tạo kết quả thành công kèm dữ liệu trả về.
    public static BookingResult<T> Success(T value) => new(BookingResultStatus.Success, value);
    // Tạo kết quả báo không tìm thấy bản ghi.
    public static BookingResult<T> NotFound() => new(BookingResultStatus.NotFound, Message: "Không tìm thấy booking.");
    // Tạo kết quả từ chối thao tác do thiếu quyền.
    public static BookingResult<T> Forbidden() => new(BookingResultStatus.Forbidden);
    // Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
    public static BookingResult<T> Conflict(string message) => new(BookingResultStatus.Conflict, Message: message);
    // Tạo kết quả kèm lỗi kiểm tra theo từng trường.
    public static BookingResult<T> Invalid(IDictionary<string, string[]> errors)
        => new(BookingResultStatus.ValidationFailed, Errors: errors);
}
