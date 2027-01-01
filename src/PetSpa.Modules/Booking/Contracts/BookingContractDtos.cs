// Định nghĩa dữ liệu lịch hẹn dùng khi bàn giao phiên, đồng bộ tiến độ hoặc tính tiền.
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Contracts;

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
