// Khai báo hợp đồng bàn giao, đồng bộ tiến độ và thanh toán lịch hẹn cho các module khác.
using System.Data.Common;
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Contracts;

public interface IBookingModule
{
    // Operation giữ khóa lịch bằng giao dịch này trước khi tạo nhóm phiên.
    // Đọc lịch đã khóa và xác định các chi tiết có thể bàn giao hoặc đã bàn giao.
    Task<BookingContractResult<BookingHandoffCandidate>> GetHandoffCandidateAsync(
        long bookingId, DbTransaction transaction, CancellationToken ct = default);

    // Ghi mốc đã tạo phiên và tập chi tiết bàn giao trong giao dịch của module gọi.
    Task<BookingContractResult<BookingHandoff>> MarkSessionsCreatedAsync(
        long bookingId, IReadOnlyCollection<long> bookingDetailIds, DbTransaction transaction, CancellationToken ct = default);

    // Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao.
    Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(
        long bookingId, long bookingDetailId, BookingDetailStatus status, DbTransaction transaction,
        CancellationToken ct = default);

    // Đọc các nhóm đã bàn giao theo mã lịch hẹn để vận hành theo dõi.
    Task<IReadOnlyList<BookingSessionGroup>> GetCurrentSessionGroupsAsync(long afterBookingId, int limit,
        CancellationToken ct);

    // Đọc thú cưng, dịch vụ và ghi chú đặc biệt của các dòng dịch vụ; Operation chỉ trả cho người được phép xem phiên.
    Task<IReadOnlyList<BookingDetailCareContext>> GetDetailCareContextsAsync(
        IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct = default);

    // Đọc lịch COMPLETED và trả các chi tiết đủ điều kiện tính tiền.
    Task<BookingContractResult<BillableBooking>> GetBillableBookingAsync(long bookingId, CancellationToken ct = default);

    // Billing gọi cùng giao dịch thu tiền. Bên gọi chịu trách nhiệm commit hoặc rollback.
    // Đánh dấu lịch đã thanh toán trong giao dịch của module gọi.
    Task<BookingContractResult<BillableBooking>> MarkPaidAsync(
        long bookingId, DbTransaction transaction, CancellationToken ct = default);
}
