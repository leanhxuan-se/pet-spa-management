// Lưu số tiền, phương thức và trạng thái của từng lần thanh toán hóa đơn.
using PetSpa.Modules.Billing.Domain.Enums;

namespace PetSpa.Modules.Billing.Domain.Entities;

public class Payment
{
    public long Id { get; set; }

    // Khóa ngoại đến hóa đơn trong module Billing.
    public long InvoiceId { get; set; }

    public decimal Amount { get; set; }

    public PaymentMethod PaymentMethod { get; set; }

    public PaymentStatus Status { get; set; }

    public string? TransactionReference { get; set; }

    public string? IdempotencyKey { get; set; }

    public DateTime? PaidAt { get; set; }

    // Tài khoản thu tiền (ID logic sang Auth, không FK).
    public long? CollectedByAccountId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    // Thuộc tính điều hướng đến hóa đơn trong module Billing.
    public Invoice Invoice { get; set; } = null!;
}
