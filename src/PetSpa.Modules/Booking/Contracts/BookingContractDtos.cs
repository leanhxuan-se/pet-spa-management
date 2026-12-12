// Định nghĩa dữ liệu lịch hẹn dùng khi bàn giao phiên, đồng bộ tiến độ hoặc tính tiền.
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Contracts;

public enum BookingContractStatus { Success, NotFound, Conflict }

public sealed record BookingContractResult<T>(BookingContractStatus Status, T? Value = default, string? Message = null)
{
    // Tạo kết quả thành công kèm dữ liệu trả về.
    internal static BookingContractResult<T> Success(T value) => new(BookingContractStatus.Success, value);
    // Tạo kết quả báo không tìm thấy bản ghi.
    internal static BookingContractResult<T> NotFound() => new(BookingContractStatus.NotFound, Message: "Không tìm thấy lịch.");
    // Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
    internal static BookingContractResult<T> Conflict(string message) => new(BookingContractStatus.Conflict, Message: message);
}

public sealed record BookingHandoffCandidate(long BookingId, long PetId, DateTime? BookingTime,
    IReadOnlyList<BookingSessionDetail> Details, DateTime? SessionsCreatedAt);

public sealed record BookingHandoff(long BookingId, DateTime SessionsCreatedAt, IReadOnlyList<long> BookingDetailIds);

public sealed record BookingSessionGroup(long BookingId, BookingStatus Status,
    DateTime? SessionsCreatedAt, IReadOnlyList<long> HandedOffDetailIds);

public sealed record BookingSessionDetail(long BookingDetailId, long ServiceOptionId, BookingDetailStatus Status);

// Thông tin chăm sóc của một dòng dịch vụ để nhân viên được giao biết thực hiện việc gì cho thú cưng nào.
// Không chứa tên hay số điện thoại khách.
public sealed record BookingDetailCareContext(long BookingDetailId, string PetName, string Species,
    decimal? WeightKg, string ServiceName, string? SpecialNote);

public sealed record BillableBooking(long BookingId, long CustomerId, BookingStatus Status,
    IReadOnlyList<BillableBookingDetail> Details);

public sealed record BillableBookingDetail(long BookingDetailId, long ServiceOptionId, decimal UnitPrice);
