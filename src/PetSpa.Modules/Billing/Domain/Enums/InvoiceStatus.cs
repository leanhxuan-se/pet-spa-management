// Khai báo các trạng thái được lưu cho hóa đơn.
namespace PetSpa.Modules.Billing.Domain.Enums;

public enum InvoiceStatus
{
    DRAFT,
    UNPAID,
    PARTIALLY_PAID,
    PAID,
    CANCELLED
}