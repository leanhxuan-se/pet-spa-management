// Khai báo truy vấn hóa đơn còn hiệu lực theo mã lịch hẹn cho các module khác.
namespace PetSpa.Modules.Billing.Contracts;

public interface IBillingModule
{
    // Lấy các mã lịch hẹn có ít nhất một hóa đơn còn hiệu lực.
    Task<IReadOnlyList<long>> GetBookingIdsWithActiveInvoicesAsync(long[] bookingIds, CancellationToken ct);

    // Lấy trạng thái hóa đơn còn hiệu lực của từng lịch hẹn; lịch chưa có hóa đơn hiệu lực không có trong kết quả.
    Task<IReadOnlyList<BookingInvoiceState>> GetActiveInvoiceStatesAsync(long[] bookingIds, CancellationToken ct);
}

// Lịch hẹn có hóa đơn còn hiệu lực; Paid cho biết hóa đơn đã thu đủ (PAID) hay còn chờ thu.
public sealed record BookingInvoiceState(long BookingId, bool Paid);
