// Khai báo truy vấn hóa đơn còn hiệu lực theo mã lịch hẹn cho các module khác.
namespace PetSpa.Modules.Billing.Contracts;

public interface IBillingModule
{
    // Lấy các mã lịch hẹn có ít nhất một hóa đơn còn hiệu lực.
    Task<IReadOnlyList<long>> GetBookingIdsWithActiveInvoicesAsync(long[] bookingIds, CancellationToken ct);
}
