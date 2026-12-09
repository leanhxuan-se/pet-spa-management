// Lưu tổng tiền, trạng thái và các dòng chi tiết của hóa đơn cho lịch hẹn.
using System.Linq.Expressions;
using PetSpa.Modules.Billing.Domain.Enums;

namespace PetSpa.Modules.Billing.Domain.Entities;

public class Invoice
{
    public long Id { get; set; }

    // Tham chiếu bằng mã đến dữ liệu do module Booking quản lý.
    public long BookingId { get; set; }

    public decimal Subtotal { get; set; }

    public decimal DiscountAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public InvoiceStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public DateTime? PaidAt { get; set; }

    // Thuộc tính điều hướng giữa các bảng do module Billing quản lý.
    public ICollection<InvoiceItem> Items { get; set; }
        = new List<InvoiceItem>();

    public ICollection<Payment> Payments { get; set; }
        = new List<Payment>();

    internal static Expression<Func<Invoice, bool>> ActiveForBookings(long[] bookingIds)
        => invoice => bookingIds.Contains(invoice.BookingId) && invoice.Status != InvoiceStatus.CANCELLED;
}
