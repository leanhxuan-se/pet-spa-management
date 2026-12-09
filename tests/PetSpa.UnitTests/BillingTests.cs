using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Domain.Enums;

namespace PetSpa.UnitTests;

// Chọn hóa đơn còn hiệu lực của booking (BR-BILL-01).
public sealed class BillingTests
{
    private static readonly Func<Invoice, bool> ActiveForBooking21 = Invoice.ActiveForBookings([21]).Compile();

    [Theory]
    [InlineData(21, InvoiceStatus.PAID, true)]
    [InlineData(21, InvoiceStatus.UNPAID, true)]
    [InlineData(21, InvoiceStatus.CANCELLED, false)]
    [InlineData(22, InvoiceStatus.UNPAID, false)]
    public void Active_invoice_excludes_cancelled_and_other_bookings(long bookingId, InvoiceStatus status, bool expected)
        => Assert.Equal(expected, ActiveForBooking21(new Invoice { BookingId = bookingId, Status = status }));
}
