// Xử lý truy vấn những lịch hẹn đã có hóa đơn còn hiệu lực.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Billing.Contracts;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Billing.Infrastructure.Persistence;

namespace PetSpa.Modules.Billing.Infrastructure.Services;

internal sealed class BillingModuleContract(BillingDbContext db) : IBillingModule
{
    // Lấy các mã lịch hẹn có ít nhất một hóa đơn còn hiệu lực.
    public async Task<IReadOnlyList<long>> GetBookingIdsWithActiveInvoicesAsync(long[] bookingIds, CancellationToken ct)
        => await db.Set<Invoice>().AsNoTracking()
            .Where(Invoice.ActiveForBookings(bookingIds))
            .Select(invoice => invoice.BookingId)
            .Distinct()
            .ToListAsync(ct);

    // Lấy trạng thái hóa đơn còn hiệu lực của từng lịch hẹn; ux_invoice_active_booking bảo đảm mỗi lịch có tối đa một.
    public async Task<IReadOnlyList<BookingInvoiceState>> GetActiveInvoiceStatesAsync(long[] bookingIds, CancellationToken ct)
    {
        // Không có lịch nào thì không cần hỏi DB.
        if (bookingIds.Length == 0)
            return [];

        return await db.Set<Invoice>().AsNoTracking()
            .Where(Invoice.ActiveForBookings(bookingIds))
            .Select(invoice => new BookingInvoiceState(invoice.BookingId, invoice.Status == InvoiceStatus.PAID))
            .ToListAsync(ct);
    }
}
