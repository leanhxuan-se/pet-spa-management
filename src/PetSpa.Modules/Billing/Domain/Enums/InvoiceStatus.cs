// Khai báo các trạng thái được lưu cho hóa đơn.
namespace PetSpa.Modules.Billing.Domain.Enums;

public enum InvoiceStatus
{
    // DRAFT và PARTIALLY_PAID thuộc mô hình Billing trong ERD nhưng luồng BILL-01..03 hiện chỉ dùng UNPAID -> PAID.
    DRAFT,
    UNPAID,
    PARTIALLY_PAID,
    PAID,
    CANCELLED
}