// Định nghĩa dữ liệu truy vấn và trả về của hóa đơn, dòng dịch vụ và khoản thu.
using PetSpa.Modules.Billing.Domain.Enums;

namespace PetSpa.Modules.Billing.Application.Dtos;

internal sealed record InvoiceQuery(long? BookingId, InvoiceStatus? Status,
    DateTime? From, DateTime? To, long? Cursor, int PageSize);

public sealed record InvoicePageDto(IReadOnlyList<InvoiceSummaryDto> Items, long? NextCursor);

public sealed record InvoiceSummaryDto(long Id, long BookingId, decimal Subtotal, decimal DiscountAmount,
    decimal TotalAmount, InvoiceStatus Status, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PaidAt);

public sealed record InvoiceDto(long Id, long BookingId, decimal Subtotal, decimal DiscountAmount,
    decimal TotalAmount, InvoiceStatus Status, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PaidAt,
    IReadOnlyList<InvoiceItemDto> Items, IReadOnlyList<PaymentDto> Payments);

public sealed record InvoiceItemDto(long Id, long BookingDetailId, string Description, decimal UnitPrice);

public sealed record PaymentDto(long Id, long InvoiceId, decimal Amount, PaymentMethod PaymentMethod,
    PaymentStatus Status, string? TransactionReference, DateTime? PaidAt, DateTime CreatedAt);

public sealed record PaymentReceiptDto(PaymentDto Payment, InvoiceSummaryDto Invoice);
