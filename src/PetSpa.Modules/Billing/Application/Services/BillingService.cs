using System.Data.Common;
using PetSpa.Modules.Billing.Application.Abstractions;
using PetSpa.Modules.Billing.Application.Dtos;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Resource.Contracts;
using PetSpa.SharedKernel.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace PetSpa.Modules.Billing.Application.Services;

internal sealed class BillingService(
    IBillingRepository invoices, IBookingModule booking, IResourceModule resource, ILogger<BillingService> logger)
{
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    internal async Task<Result<InvoiceDto>> CreateAsync(long bookingId, CancellationToken ct)
    {
        if (bookingId <= 0)
            return Result<InvoiceDto>.BadRequest(nameof(bookingId), "Mã lịch hẹn phải lớn hơn 0.");

        var existing = await invoices.FindActiveAsync(bookingId, ct);
        if (existing is not null)
            return await SettleFreeInvoiceAsync(Result<InvoiceDto>.Success(ToDetail(existing)), ct);

        var billable = await booking.GetBillableBookingAsync(bookingId, ct);
        if (billable.Status == BookingContractStatus.NotFound)
            return Result<InvoiceDto>.NotFound(billable.Message!);
        if (billable.Value is not { Details.Count: > 0 } source)
            return await FindAfterConcurrentCreateAsync(bookingId,
                billable.Message ?? "Lịch chưa đủ dữ liệu lập hóa đơn.", ct);

        var optionIds = source.Details.Select(detail => detail.ServiceOptionId).Distinct().ToArray();
        var descriptions = (await resource.GetServiceOptionDescriptionsAsync(optionIds, ct))
            .ToDictionary(option => option.Id);

        var now = UtcNow();
        var invoice = new Invoice
        {
            BookingId = bookingId,
            Status = InvoiceStatus.UNPAID,
            CreatedAt = now,
            UpdatedAt = now,
            FinishedAt = now
        };
        foreach (var detail in source.Details)
        {
            if (!descriptions.TryGetValue(detail.ServiceOptionId, out var option) ||
                string.IsNullOrWhiteSpace(option.ServiceName) || !IsMoney(detail.UnitPrice) ||
                detail.UnitPrice > MaxAmount - invoice.Subtotal)
            {
                return Result<InvoiceDto>.Conflict("Thiếu mô tả dịch vụ hoặc đơn giá trên lịch hẹn không hợp lệ.");
            }

            invoice.Items.Add(new InvoiceItem
            {
                BookingDetailId = detail.BookingDetailId,
                Description = option.ServiceName,
                Quantity = 1,
                UnitPrice = detail.UnitPrice,
                Amount = detail.UnitPrice
            });
            invoice.Subtotal += detail.UnitPrice;
        }

        invoice.TotalAmount = invoice.Subtotal;
        return await invoices.TryAddAsync(invoice, ct)
            ? await SettleFreeInvoiceAsync(Result<InvoiceDto>.Created(ToDetail(invoice)), ct)
            : await FindAfterConcurrentCreateAsync(bookingId, "Hóa đơn đã thay đổi. Vui lòng thử lại.", ct);
    }

    internal async Task<Result<InvoiceDto>> GetAsync(long id, CancellationToken ct)
        => await invoices.GetAsync(id, ct) is { } invoice
            ? Result<InvoiceDto>.Success(ToDetail(invoice))
            : Result<InvoiceDto>.NotFound("Không tìm thấy hóa đơn.");

    internal async Task<InvoicePageDto> ReadPageAsync(InvoiceQuery query, CancellationToken ct)
    {
        var invoicesOnPage = await invoices.ReadPageAsync(query, ct);
        var items = invoicesOnPage.Take(query.PageSize).Select(ToSummary).ToArray();
        return new(items, invoicesOnPage.Count > query.PageSize ? items[^1].Id : null);
    }

    internal Task<Result<InvoiceSummaryDto>> SetDiscountAsync(long id, decimal? discountAmount, CancellationToken ct)
        => invoices.WithLockedInvoiceAsync(id, async (invoice, transaction) =>
        {
            // Gửi lại đúng mức giảm đã đóng hóa đơn 0 đồng thì trả kết quả cũ.
            if (invoice is { Status: InvoiceStatus.PAID, TotalAmount: 0 } && invoice.DiscountAmount == discountAmount)
                return Result<InvoiceSummaryDto>.Success(ToSummary(invoice));
            if (invoice.Status != InvoiceStatus.UNPAID)
                return Result<InvoiceSummaryDto>.Conflict("Chỉ có thể giảm giá cho hóa đơn UNPAID.");
            if (discountAmount is not { } discount || !IsMoney(discount) || discount > invoice.Subtotal)
                return Invalid<InvoiceSummaryDto>(nameof(discountAmount), "Mức giảm phải từ 0 đến tạm tính và có tối đa hai chữ số thập phân.");

            if (invoice.DiscountAmount != discount)
            {
                invoice.DiscountAmount = discount;
                invoice.TotalAmount = invoice.Subtotal - discount;
                invoice.UpdatedAt = UtcNow();
                await invoices.SaveAsync(ct);
            }

            if (invoice.TotalAmount == 0 && await CloseFreeInvoiceAsync(invoice, transaction, ct) is { } refusal)
                return Result<InvoiceSummaryDto>.Conflict(refusal);

            return Result<InvoiceSummaryDto>.Success(ToSummary(invoice));
        }, ct);

    internal Task<Result<PaymentReceiptDto>> RecordPaymentAsync(long id, string idempotencyKey, decimal? amount,
        PaymentMethod? paymentMethod, string? transactionReference, long? collectedByAccountId, CancellationToken ct)
        => invoices.WithLockedInvoiceAsync(id, async (invoice, transaction) =>
        {
            if (await invoices.FindPaymentAsync(idempotencyKey, ct) is { } previous)
            {
                if (previous.InvoiceId == id && previous.Status == PaymentStatus.SUCCESS &&
                    previous.Amount == amount && previous.PaymentMethod == paymentMethod &&
                    previous.TransactionReference == transactionReference)
                {
                    logger.LogInformation("Payment retry for invoice {InvoiceId} returned the recorded payment {PaymentId}.",
                        id, previous.Id);
                    return Result<PaymentReceiptDto>.Success(ToReceipt(invoice, previous));
                }

                logger.LogWarning("Idempotency-Key reused with a different payment request for invoice {InvoiceId} " +
                    "(recorded payment {PaymentId} on invoice {RecordedInvoiceId}).", id, previous.Id, previous.InvoiceId);
                return Result<PaymentReceiptDto>.Conflict("Idempotency-Key đã được sử dụng cho yêu cầu khác.");
            }

            if (invoice.Status != InvoiceStatus.UNPAID || invoice.Payments.Any(p => p.Status == PaymentStatus.SUCCESS))
                return Result<PaymentReceiptDto>.Conflict("Hóa đơn không còn đủ điều kiện thu tiền.");
            if (amount is not { } value || !IsMoney(value) || value <= 0 || value != invoice.TotalAmount)
                return Invalid<PaymentReceiptDto>(nameof(amount), "Số tiền phải lớn hơn 0 và bằng tổng phải thu.");
            if (paymentMethod is not (PaymentMethod.CASH or PaymentMethod.BANK_TRANSFER))
                return Invalid<PaymentReceiptDto>(nameof(paymentMethod), "Phương thức phải là CASH hoặc BANK_TRANSFER.");
            if (transactionReference is { Length: > 255 } || transactionReference?.Contains('\0') == true)
                return Invalid<PaymentReceiptDto>(nameof(transactionReference), "Mã giao dịch phải là văn bản hợp lệ tối đa 255 ký tự.");

            var now = UtcNow();
            var payment = new Payment
            {
                InvoiceId = id,
                Amount = value,
                PaymentMethod = paymentMethod.Value,
                Status = PaymentStatus.SUCCESS,
                TransactionReference = transactionReference,
                IdempotencyKey = idempotencyKey,
                CreatedAt = now,
                UpdatedAt = now,
                PaidAt = now,
                CollectedByAccountId = collectedByAccountId
            };
            invoice.Payments.Add(payment);
            invoice.Status = InvoiceStatus.PAID;
            invoice.PaidAt = now;
            invoice.UpdatedAt = now;
            await invoices.SaveAsync(ct);

            var paid = await booking.MarkPaidAsync(invoice.BookingId, transaction, ct);
            if (paid.Status != BookingContractStatus.Success)
            {
                // Không commit: lần thu, hóa đơn PAID và booking PAID cùng được hoàn tác (BR-BILL-08).
                logger.LogWarning("Payment for invoice {InvoiceId} rolled back: booking {BookingId} could not be marked PAID ({Status}).",
                    id, invoice.BookingId, paid.Status);
                return Result<PaymentReceiptDto>.Conflict(paid.Message ?? "Không thể đánh dấu lịch hẹn đã thanh toán.");
            }

            logger.LogInformation("Payment {PaymentId} recorded for invoice {InvoiceId} ({Method}); booking {BookingId} is PAID.",
                payment.Id, id, payment.PaymentMethod, invoice.BookingId);
            return Result<PaymentReceiptDto>.Created(ToReceipt(invoice, payment));
        }, ct);

    // Hóa đơn 0 đồng không có khoản nào để thu nên được đóng ngay sau khi lập (D-16).
    // Nếu bước này lỗi tạm thời, gửi lại yêu cầu lập hóa đơn sẽ đóng tiếp.
    private async Task<Result<InvoiceDto>> SettleFreeInvoiceAsync(Result<InvoiceDto> result, CancellationToken ct)
    {
        if (result.Value is not { Status: InvoiceStatus.UNPAID, TotalAmount: 0 } free)
            return result;

        var settled = await invoices.WithLockedInvoiceAsync(free.Id, async (invoice, transaction) =>
            invoice is { Status: InvoiceStatus.UNPAID, TotalAmount: 0 } &&
            await CloseFreeInvoiceAsync(invoice, transaction, ct) is { } refusal
                ? Result<InvoiceDto>.Conflict(refusal)
                : Result<InvoiceDto>.Success(ToDetail(invoice)), ct);
        return settled.Status == ResultStatus.Success && result.Status == ResultStatus.Created
            ? Result<InvoiceDto>.Created(settled.Value!)
            : settled;
    }

    // Chuyển hóa đơn 0 đồng và lịch sang PAID trong giao dịch đang khóa hóa đơn, không ghi Payment.
    // Trả lý do khi Booking từ chối; bên gọi trả lỗi để giao dịch hoàn tác.
    private async Task<string?> CloseFreeInvoiceAsync(Invoice invoice, DbTransaction transaction, CancellationToken ct)
    {
        var now = UtcNow();
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAt = now;
        invoice.UpdatedAt = now;
        await invoices.SaveAsync(ct);

        var paid = await booking.MarkPaidAsync(invoice.BookingId, transaction, ct);
        if (paid.Status != BookingContractStatus.Success)
        {
            logger.LogWarning("Free invoice {InvoiceId} rolled back: booking {BookingId} could not be marked PAID ({Status}).",
                invoice.Id, invoice.BookingId, paid.Status);
            return paid.Message ?? "Không thể đánh dấu lịch hẹn đã thanh toán.";
        }

        logger.LogInformation("Free invoice {InvoiceId} closed without a payment; booking {BookingId} is PAID.",
            invoice.Id, invoice.BookingId);
        return null;
    }

    private async Task<Result<InvoiceDto>> FindAfterConcurrentCreateAsync(long bookingId, string message, CancellationToken ct)
        => await invoices.FindActiveAsync(bookingId, ct) is { } invoice
            ? await SettleFreeInvoiceAsync(Result<InvoiceDto>.Success(ToDetail(invoice)), ct)
            : Result<InvoiceDto>.Conflict(message);

    private static bool IsMoney(decimal amount) => amount >= 0 && amount <= MaxAmount && decimal.Round(amount, 2) == amount;

    private static DateTime UtcNow()
    {
        var now = DateTime.UtcNow;
        return now.AddTicks(-(now.Ticks % 10));
    }

    private static Result<T> Invalid<T>(string field, string message)
        => Result<T>.Unprocessable(new Dictionary<string, string[]> { [field] = [message] });

    private static InvoiceSummaryDto ToSummary(Invoice invoice) => new(invoice.Id, invoice.BookingId, invoice.Subtotal,
        invoice.DiscountAmount, invoice.TotalAmount, invoice.Status, invoice.CreatedAt, invoice.UpdatedAt, invoice.PaidAt);

    private static InvoiceDto ToDetail(Invoice invoice) => new(invoice.Id, invoice.BookingId, invoice.Subtotal,
        invoice.DiscountAmount, invoice.TotalAmount, invoice.Status, invoice.CreatedAt, invoice.UpdatedAt, invoice.PaidAt,
        invoice.Items.OrderBy(item => item.Id).Select(item => new InvoiceItemDto(
            item.Id, item.BookingDetailId, item.Description, item.Quantity, item.UnitPrice, item.Amount)).ToArray(),
        invoice.Payments.OrderBy(payment => payment.Id).Select(ToPayment).ToArray());

    private static PaymentDto ToPayment(Payment payment) => new(payment.Id, payment.InvoiceId, payment.Amount,
        payment.PaymentMethod, payment.Status, payment.TransactionReference, payment.PaidAt, payment.CreatedAt);

    private static PaymentReceiptDto ToReceipt(Invoice invoice, Payment payment)
        => new(ToPayment(payment), ToSummary(invoice), "PAID");
}
