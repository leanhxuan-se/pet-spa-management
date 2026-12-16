// Xử lý lập hóa đơn, giảm giá và ghi nhận thanh toán.
using PetSpa.Modules.Billing.Application.Abstractions;
using PetSpa.Modules.Billing.Application.Dtos;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Resource.Contracts;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Domain;
using Microsoft.Extensions.Logging;

namespace PetSpa.Modules.Billing.Application.Services;

internal sealed class BillingService(
    IBillingRepository invoices, IBookingModule booking, IResourceModule resource, ILogger<BillingService> logger)
{
    // Số tiền lớn nhất mà cột numeric(18,2) trong DB lưu được.
    private const decimal MaxAmount = 9_999_999_999_999_999.99m;

    // Lập hóa đơn cho lịch hẹn đã chốt. Gọi lại khi lịch đã có hóa đơn thì trả hóa đơn cũ.
    internal async Task<Result<InvoiceDto>> CreateAsync(long bookingId, CancellationToken ct)
    {
        // 1. Kiểm tra mã lịch hẹn.
        if (bookingId <= 0)
            return Result<InvoiceDto>.BadRequest(nameof(bookingId), "Mã lịch hẹn phải lớn hơn 0.");

        // 2. Lịch đã có hóa đơn còn hiệu lực thì trả lại hóa đơn đó, không lập thêm.
        var existing = await invoices.FindActiveAsync(bookingId, ct);
        if (existing is not null)
            return await SettleFreeInvoiceAsync(Result<InvoiceDto>.Success(ToDetail(existing)), ct);

        // 3. Hỏi module Booking các dòng dịch vụ được tính tiền.
        var billable = await booking.GetBillableBookingAsync(bookingId, ct);
        if (billable.Status == BookingContractStatus.NotFound)
            return Result<InvoiceDto>.NotFound(billable.Message!);

        var source = billable.Value;
        if (source is null || source.Details.Count == 0)
        {
            var reason = billable.Message ?? "Lịch chưa đủ dữ liệu lập hóa đơn.";
            return await FindAfterConcurrentCreateAsync(bookingId, reason, ct);
        }

        // 4. Hỏi module Resource tên dịch vụ để in trên từng dòng hóa đơn.
        var optionIds = source.Details.Select(detail => detail.ServiceOptionId).Distinct().ToArray();
        var optionList = await resource.GetServiceOptionDescriptionsAsync(optionIds, ct);
        var descriptions = optionList.ToDictionary(option => option.Id);

        // 5. Tạo hóa đơn UNPAID rồi thêm từng dòng, cộng dồn tạm tính.
        var now = UtcNow();
        var invoice = new Invoice
        {
            BookingId = bookingId,
            Status = InvoiceStatus.UNPAID,
            CreatedAt = now,
            UpdatedAt = now
        };
        foreach (var detail in source.Details)
        {
            // Dừng nếu thiếu tên dịch vụ, đơn giá sai hoặc tổng vượt giới hạn của cột tiền.
            var hasDescription = descriptions.TryGetValue(detail.ServiceOptionId, out var option)
                && !string.IsNullOrWhiteSpace(option.ServiceName);
            var subtotalTooLarge = detail.UnitPrice > MaxAmount - invoice.Subtotal;
            if (!hasDescription || !IsMoney(detail.UnitPrice) || subtotalTooLarge)
                return Result<InvoiceDto>.Conflict("Thiếu mô tả dịch vụ hoặc đơn giá trên lịch hẹn không hợp lệ.");

            invoice.Items.Add(new InvoiceItem
            {
                BookingDetailId = detail.BookingDetailId,
                Description = option!.ServiceName,
                UnitPrice = detail.UnitPrice
            });
            invoice.Subtotal += detail.UnitPrice;
        }
        invoice.TotalAmount = invoice.Subtotal;

        // 6. Lưu hóa đơn. Nếu một yêu cầu khác vừa lập trước (trùng chỉ mục unique), đọc lại hóa đơn của yêu cầu đó.
        var added = await invoices.TryAddAsync(invoice, ct);
        if (!added)
            return await FindAfterConcurrentCreateAsync(bookingId, "Hóa đơn đã thay đổi. Vui lòng thử lại.", ct);

        // 7. Hóa đơn 0 đồng được đóng ngay (D-16).
        return await SettleFreeInvoiceAsync(Result<InvoiceDto>.Created(ToDetail(invoice)), ct);
    }

    // Đọc chi tiết một hóa đơn.
    internal async Task<Result<InvoiceDto>> GetAsync(long id, CancellationToken ct)
    {
        var invoice = await invoices.GetAsync(id, ct);
        if (invoice is null)
            return Result<InvoiceDto>.NotFound("Không tìm thấy hóa đơn.");

        return Result<InvoiceDto>.Success(ToDetail(invoice));
    }

    // Đọc một trang hóa đơn. Repository đọc dư một dòng để biết còn trang sau hay không.
    internal async Task<InvoicePageDto> ReadPageAsync(InvoiceQuery query, CancellationToken ct)
    {
        var rows = await invoices.ReadPageAsync(query, ct);
        var items = rows.Take(query.PageSize).Select(ToSummary).ToArray();

        long? nextCursor = null;
        if (rows.Count > query.PageSize)
            nextCursor = items[^1].Id;

        return new(items, nextCursor);
    }

    // Đặt mức giảm giá cho hóa đơn UNPAID; nếu tổng còn 0 đồng thì đóng hóa đơn luôn.
    internal Task<Result<InvoiceSummaryDto>> SetDiscountAsync(long id, decimal? discountAmount, CancellationToken ct)
        => invoices.WithInvoiceAsync(id, async invoice =>
        {
            // 1. Gửi lại đúng mức giảm đã làm hóa đơn về 0 đồng (và đã đóng) thì trả kết quả cũ.
            var alreadyClosedByThisDiscount = invoice.Status == InvoiceStatus.PAID
                && invoice.TotalAmount == 0
                && invoice.DiscountAmount == discountAmount;
            if (alreadyClosedByThisDiscount)
                return Result<InvoiceSummaryDto>.Success(ToSummary(invoice));

            // 2. Chỉ hóa đơn UNPAID mới được giảm giá.
            if (invoice.Status != InvoiceStatus.UNPAID)
                return Result<InvoiceSummaryDto>.Conflict("Chỉ có thể giảm giá cho hóa đơn UNPAID.");

            // 3. Mức giảm phải là số tiền hợp lệ và không lớn hơn tạm tính.
            if (discountAmount is null || !IsMoney(discountAmount.Value) || discountAmount.Value > invoice.Subtotal)
                return Invalid<InvoiceSummaryDto>(nameof(discountAmount), "Mức giảm phải từ 0 đến tạm tính và có tối đa hai chữ số thập phân.");
            var discount = discountAmount.Value;

            // 4. Chỉ ghi DB khi mức giảm thật sự thay đổi.
            if (invoice.DiscountAmount != discount)
            {
                invoice.DiscountAmount = discount;
                invoice.TotalAmount = invoice.Subtotal - discount;
                invoice.UpdatedAt = UtcNow();
                await invoices.SaveAsync(ct);
            }

            // 5. Giảm hết tiền thì không còn gì để thu: đóng hóa đơn (D-16).
            if (invoice.TotalAmount == 0)
                await CloseFreeInvoiceAsync(invoice, ct);

            return Result<InvoiceSummaryDto>.Success(ToSummary(invoice));
        }, ct);

    // Ghi nhận khoản thu tiền mặt hoặc chuyển khoản và chuyển hóa đơn sang PAID.
    internal Task<Result<PaymentReceiptDto>> RecordPaymentAsync(long id, decimal? amount,
        PaymentMethod? paymentMethod, string? transactionReference, long? collectedByAccountId, CancellationToken ct)
        => invoices.WithInvoiceAsync(id, async invoice =>
        {
            // 1. Hóa đơn phải còn UNPAID và chưa có khoản thu thành công nào.
            var hasSuccessfulPayment = invoice.Payments.Any(p => p.Status == PaymentStatus.SUCCESS);
            if (invoice.Status != InvoiceStatus.UNPAID || hasSuccessfulPayment)
                return Result<PaymentReceiptDto>.Conflict("Hóa đơn không còn đủ điều kiện thu tiền.");

            // 2. Kiểm tra số tiền: phải dương và bằng đúng tổng phải thu.
            if (amount is null || !IsMoney(amount.Value) || amount.Value <= 0 || amount.Value != invoice.TotalAmount)
                return Invalid<PaymentReceiptDto>(nameof(amount), "Số tiền phải lớn hơn 0 và bằng tổng phải thu.");

            // 3. Kiểm tra phương thức thanh toán và mã giao dịch.
            if (paymentMethod != PaymentMethod.CASH && paymentMethod != PaymentMethod.BANK_TRANSFER)
                return Invalid<PaymentReceiptDto>(nameof(paymentMethod), "Phương thức phải là CASH hoặc BANK_TRANSFER.");
            if (transactionReference is not null && (transactionReference.Length > 255 || transactionReference.Contains('\0')))
                return Invalid<PaymentReceiptDto>(nameof(transactionReference), "Mã giao dịch phải là văn bản hợp lệ tối đa 255 ký tự.");

            // 4. Tạo khoản thu và chuyển hóa đơn sang PAID.
            var now = UtcNow();
            var payment = new Payment
            {
                InvoiceId = id,
                Amount = amount.Value,
                PaymentMethod = paymentMethod.Value,
                Status = PaymentStatus.SUCCESS,
                TransactionReference = transactionReference,
                CreatedAt = now,
                UpdatedAt = now,
                PaidAt = now,
                CollectedByAccountId = collectedByAccountId
            };
            invoice.Payments.Add(payment);
            invoice.Status = InvoiceStatus.PAID;
            invoice.PaidAt = now;
            invoice.UpdatedAt = now;

            // 5. Lưu rồi ghi log để tra cứu khi đối soát.
            await invoices.SaveAsync(ct);
            logger.LogInformation("Payment {PaymentId} recorded for invoice {InvoiceId} ({Method}) of booking {BookingId}.",
                payment.Id, id, payment.PaymentMethod, invoice.BookingId);
            return Result<PaymentReceiptDto>.Created(ToReceipt(invoice, payment));
        }, ct);

    // Hóa đơn 0 đồng không có khoản nào để thu nên được đóng ngay sau khi lập (D-16).
    // Nếu bước này lỗi tạm thời, gửi lại yêu cầu lập hóa đơn sẽ đóng tiếp.
    private async Task<Result<InvoiceDto>> SettleFreeInvoiceAsync(Result<InvoiceDto> result, CancellationToken ct)
    {
        // 1. Hóa đơn có tiền phải thu, hoặc đã đóng rồi, thì giữ nguyên kết quả.
        var free = result.Value;
        if (free is null || free.Status != InvoiceStatus.UNPAID || free.TotalAmount != 0)
            return result;

        // 2. Mở giao dịch trên hóa đơn và đóng nó nếu vẫn còn UNPAID 0 đồng.
        var settled = await invoices.WithInvoiceAsync(free.Id, async invoice =>
        {
            if (invoice.Status == InvoiceStatus.UNPAID && invoice.TotalAmount == 0)
                await CloseFreeInvoiceAsync(invoice, ct);
            return Result<InvoiceDto>.Success(ToDetail(invoice));
        }, ct);

        // 3. Giữ mã 201 Created nếu hóa đơn vừa được lập ở yêu cầu này.
        if (settled.Status == ResultStatus.Success && result.Status == ResultStatus.Created)
            return Result<InvoiceDto>.Created(settled.Value!);
        return settled;
    }

    // Chuyển hóa đơn 0 đồng sang PAID trong giao dịch đang mở của hóa đơn, không ghi Payment.
    private async Task CloseFreeInvoiceAsync(Invoice invoice, CancellationToken ct)
    {
        var now = UtcNow();
        invoice.Status = InvoiceStatus.PAID;
        invoice.PaidAt = now;
        invoice.UpdatedAt = now;
        await invoices.SaveAsync(ct);

        logger.LogInformation("Free invoice {InvoiceId} of booking {BookingId} closed without a payment.",
            invoice.Id, invoice.BookingId);
    }

    // Đọc lại hóa đơn mà một yêu cầu song song vừa lập; nếu không có thì báo xung đột với lý do được truyền vào.
    private async Task<Result<InvoiceDto>> FindAfterConcurrentCreateAsync(long bookingId, string message, CancellationToken ct)
    {
        var invoice = await invoices.FindActiveAsync(bookingId, ct);
        if (invoice is null)
            return Result<InvoiceDto>.Conflict(message);

        return await SettleFreeInvoiceAsync(Result<InvoiceDto>.Success(ToDetail(invoice)), ct);
    }

    // Số tiền hợp lệ: không âm, không vượt giới hạn cột và có tối đa hai chữ số thập phân.
    private static bool IsMoney(decimal amount)
    {
        var inRange = amount >= 0 && amount <= MaxAmount;
        var hasAtMostTwoDecimals = decimal.Round(amount, 2) == amount;
        return inRange && hasAtMostTwoDecimals;
    }

    // Giờ UTC hiện tại, đã làm tròn theo độ chính xác micro giây của PostgreSQL.
    private static DateTime UtcNow() => UtcTime.Now();

    // Tạo kết quả 422 cho một trường không hợp lệ.
    private static Result<T> Invalid<T>(string field, string message)
        => Result<T>.Unprocessable(new Dictionary<string, string[]> { [field] = [message] });

    // Các hàm Map: chuyển entity sang DTO trả cho client.
    private static InvoiceSummaryDto ToSummary(Invoice invoice) => new(invoice.Id, invoice.BookingId, invoice.Subtotal,
        invoice.DiscountAmount, invoice.TotalAmount, invoice.Status, invoice.CreatedAt, invoice.UpdatedAt, invoice.PaidAt);

    private static InvoiceDto ToDetail(Invoice invoice) => new(invoice.Id, invoice.BookingId, invoice.Subtotal,
        invoice.DiscountAmount, invoice.TotalAmount, invoice.Status, invoice.CreatedAt, invoice.UpdatedAt, invoice.PaidAt,
        invoice.Items.OrderBy(item => item.Id).Select(item => new InvoiceItemDto(
            item.Id, item.BookingDetailId, item.Description, item.UnitPrice)).ToArray(),
        invoice.Payments.OrderBy(payment => payment.Id).Select(ToPayment).ToArray());

    private static PaymentDto ToPayment(Payment payment) => new(payment.Id, payment.InvoiceId, payment.Amount,
        payment.PaymentMethod, payment.Status, payment.TransactionReference, payment.PaidAt, payment.CreatedAt);

    private static PaymentReceiptDto ToReceipt(Invoice invoice, Payment payment)
        => new(ToPayment(payment), ToSummary(invoice));
}
