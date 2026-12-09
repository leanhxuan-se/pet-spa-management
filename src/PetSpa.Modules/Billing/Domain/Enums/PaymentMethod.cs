// Khai báo các phương thức thanh toán được hỗ trợ.
namespace PetSpa.Modules.Billing.Domain.Enums;

public enum PaymentMethod
{
    CASH,
    BANK_TRANSFER,
    // Chỉ để đọc các lần thu cũ trước khi có Idempotency-Key (ck_payment_method cho phép khi idempotency_key IS NULL).
    // ERD chỉ cho CASH và BANK_TRANSFER; API từ chối hai giá trị này khi ghi lần thu mới.
    CARD,
    E_WALLET
}