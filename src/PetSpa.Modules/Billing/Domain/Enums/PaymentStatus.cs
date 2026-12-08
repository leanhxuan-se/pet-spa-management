// Khai báo các trạng thái được lưu cho giao dịch thanh toán.
namespace PetSpa.Modules.Billing.Domain.Enums;

public enum PaymentStatus
{
    PENDING,
    SUCCESS,
    FAILED,
    REFUNDED
}