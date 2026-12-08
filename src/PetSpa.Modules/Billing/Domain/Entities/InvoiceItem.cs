// Lưu dịch vụ, số lượng, đơn giá và thành tiền của từng dòng hóa đơn.
namespace PetSpa.Modules.Billing.Domain.Entities;

public class InvoiceItem
{
    public long Id { get; set; }

    // Khóa ngoại đến hóa đơn trong module Billing.
    public long InvoiceId { get; set; }

    // Tham chiếu bằng mã đến dữ liệu do module Booking quản lý.
    public long BookingDetailId { get; set; }

    public string Description { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Amount { get; set; }

    // Thuộc tính điều hướng đến hóa đơn trong module Billing.
    public Invoice Invoice { get; set; } = null!;
}
