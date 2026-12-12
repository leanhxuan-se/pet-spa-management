using System.Text.Json;
using PetSpa.Modules.Billing.Contracts;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Use case Billing: lập hóa đơn (BILL-01), giảm giá (BILL-02), thu tiền (BILL-03) và tra cứu hóa đơn (BILL-04).
public sealed partial class ServerScenarioTests
{
    private const decimal DiscountAmount = 10_000.05m;
    private const decimal AmountDue = OriginalPrice - DiscountAmount;

    [Fact(Timeout = StepTimeout), Step(100)]
    public Task Billing_invoice_creation_and_snapshot() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, bookingId, firstDetail) = (S.Manager, S.Desk, S.BookingId, S.FirstDetail);
        var beforeInvoice = await ExpectAsync(Get, CurrentSessions, OK, manager);
        Require(beforeInvoice.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCreateInvoice").GetBoolean()),
            "Completed work is listed as ready for invoicing.");
        await ExpectAsync(Patch, S.BookingPath, BadRequest, desk, new { status = "paid" });
        var invoiceSubmissions = await SubmitConcurrentlyAsync("LOCK TABLE billing.invoice IN SHARE MODE", [],
            () => SendAsync(Post, Invoices, desk, new { bookingId }));
        Require(invoiceSubmissions.Select(result => result.Status).Order().SequenceEqual([OK, Created]),
            "Concurrent creation returns one 201 and one 200.");
        var firstInvoice = JsonSerializer.Deserialize<JsonElement>(invoiceSubmissions.Single(result => result.Status == Created).Text);
        var firstInvoiceId = S.FirstInvoiceId = Id(firstInvoice);
        Require(Id(JsonSerializer.Deserialize<JsonElement>(invoiceSubmissions.Single(result => result.Status == OK).Text)) == firstInvoiceId
            && await SqlAsync("SELECT count(*) FROM billing.invoice WHERE booking_id = $1", bookingId) is 1L,
            "Concurrent creation commits a single invoice and replays its ID.");
        var line = firstInvoice.GetProperty("items").EnumerateArray().Single();
        Require(firstInvoice.GetProperty("status").GetString() == "UNPAID" && firstInvoice.GetProperty("paidAt").ValueKind == JsonValueKind.Null &&
            firstInvoice.GetProperty("subtotal").GetDecimal() == OriginalPrice && firstInvoice.GetProperty("discountAmount").GetDecimal() == 0 &&
            firstInvoice.GetProperty("totalAmount").GetDecimal() == OriginalPrice && firstInvoice.GetProperty("payments").GetArrayLength() == 0 &&
            line.GetProperty("bookingDetailId").GetInt64() == firstDetail && line.GetProperty("quantity").GetInt32() == 1 &&
            line.GetProperty("unitPrice").GetDecimal() == OriginalPrice && line.GetProperty("amount").GetDecimal() == OriginalPrice &&
            line.GetProperty("description").GetString() == "Bath", "Only the completed service is billed at the saved decimal price.");
        var firstInvoicePath = $"{Invoices}/{firstInvoiceId}";
        await ExpectAsync(Patch, $"/api/services/{S.ServiceId}", OK, manager,
            new { serviceName = "Bath renamed", description = "Updated catalog copy" });
        Require((await ExpectAsync(Get, firstInvoicePath, OK, desk)).GetProperty("items")[0].GetProperty("description").GetString() == "Bath",
            "Updating Resource does not change the stored invoice snapshot.");
        var afterInvoice = await ExpectAsync(Get, CurrentSessions, OK, manager);
        Require(!afterInvoice.GetProperty("items").EnumerateArray().Any(group => group.GetProperty("bookingId").GetInt64() == bookingId),
            "An active invoice removes the booking from Operation's current work.");
        var billing = Integrations.GetRequiredService<IBillingModule>();
        Require((await billing.GetBookingIdsWithActiveInvoicesAsync([bookingId, long.MaxValue], server.Token)).SequenceEqual([bookingId]),
            "Billing returns the requested booking with an active invoice and ignores missing invoices.");
        await SqlAsync("UPDATE billing.invoice SET status = 'CANCELLED' WHERE id = $1", firstInvoiceId);
        Require((await billing.GetBookingIdsWithActiveInvoicesAsync([bookingId], server.Token)).Count == 0,
            "Billing excludes a cancelled invoice from the PostgreSQL query.");
        var afterCancellation = await ExpectAsync(Get, CurrentSessions, OK, manager);
        Require(afterCancellation.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCreateInvoice").GetBoolean()),
            "The HTTP work queue allows invoicing again when the previous invoice is cancelled.");
        await ExpectAsync(Patch, firstInvoicePath, Conflict, manager, new { discountAmount = 0 });
        await ExpectAsync(Post, firstInvoicePath + "/payments", Conflict, desk,
            new { amount = OriginalPrice, paymentMethod = "CASH" }, "cancelled-invoice");
        var replacement = await ExpectAsync(Post, Invoices, Created, manager, new { bookingId });
        var invoiceId = S.InvoiceId = Id(replacement);
        S.ReplacementCreatedAt = replacement.GetProperty("createdAt").GetDateTime();
        Require(invoiceId != firstInvoiceId && replacement.GetProperty("items")[0].GetProperty("description").GetString() == "Bath renamed" &&
            replacement.GetProperty("totalAmount").GetDecimal() == OriginalPrice, "A replacement invoice snapshots the latest description and original price.");
        Console.WriteLine("PASS BILL-01: eligibility, snapshot, concurrent creation, retry, and Operation queue.");
    });

    [Fact(Timeout = StepTimeout), Step(110)]
    public Task Billing_discount() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, staff, admin, invoicePath) = (S.Manager, S.Desk, S.Staff, S.Admin, S.InvoicePath);
        var discountPath = invoicePath;
        await ExpectAsync(Patch, discountPath, Forbidden, staff, new { discountAmount = 0 });
        await ExpectAsync(Patch, discountPath, Forbidden, admin, new { discountAmount = 0 });
        await ExpectAsync(Patch, $"{Invoices}/{long.MaxValue}", NotFound, manager, new { discountAmount = 0 });
        foreach (var invalidDiscount in new[] { -1m, OriginalPrice + 0.01m, 0.001m })
            await ExpectAsync(Patch, discountPath, UnprocessableEntity, manager, new { discountAmount = invalidDiscount });
        await ExpectAsync(Patch, discountPath, UnprocessableEntity, manager, new { });
        Require((await ExpectAsync(Get, invoicePath, OK, desk)).GetProperty("totalAmount").GetDecimal() == OriginalPrice,
            "Rejected discounts leave the invoice total unchanged.");
        var paymentPath = invoicePath + "/payments";
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk, new { amount = 0, paymentMethod = "CASH" }, "zero-amount");
        var discountRequest = new { discountAmount = DiscountAmount };
        // Lễ tân đặt mức giảm, quản lý gửi lại: cả hai vai trò đều được phép.
        var discounted = await ExpectAsync(Patch, discountPath, OK, desk, discountRequest);
        Require(discounted.GetProperty("subtotal").GetDecimal() == OriginalPrice &&
            discounted.GetProperty("discountAmount").GetDecimal() == DiscountAmount &&
            discounted.GetProperty("totalAmount").GetDecimal() == AmountDue &&
            discounted.GetRawText() == (await ExpectAsync(Patch, discountPath, OK, manager, discountRequest)).GetRawText(),
            "Discount replaces the previous value and replay returns the same totals and timestamp.");
        await FreeInvoicesCloseWithoutPaymentAsync();
        Console.WriteLine("PASS BILL-02: front desk permission, amount bounds, decimal arithmetic, UNPAID and idempotent discount.");
    });

    [Fact(Timeout = StepTimeout), Step(120)]
    public Task Billing_cash_and_bank_payments() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, staff, bookingId, invoiceId) = (S.Manager, S.Desk, S.Staff, S.BookingId, S.InvoiceId);
        var paymentPath = S.InvoicePath + "/payments";
        var discountPath = S.InvoicePath;
        var cashRequest = new { amount = AmountDue, paymentMethod = "CASH" };
        const string cashKey = "billing-e2e-cash";
        await ExpectAsync(Post, paymentPath, Forbidden, staff, cashRequest, cashKey);
        await ExpectAsync(Post, paymentPath, BadRequest, desk, cashRequest);
        await ExpectAsync(Post, paymentPath, BadRequest, desk, cashRequest, "too,many");
        await ExpectAsync(Post, $"{Invoices}/{long.MaxValue}/payments", NotFound, desk, cashRequest, cashKey);
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk, cashRequest with { amount = AmountDue - 0.01m }, cashKey);
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk, cashRequest with { paymentMethod = "CARD" }, cashKey);
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk,
            new { cashRequest.amount, cashRequest.paymentMethod, transactionReference = new string('x', 256) }, cashKey);

        await SqlAsync("UPDATE booking.booking SET status = 'PAID' WHERE id = $1", bookingId);
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest, cashKey);
        await AssertUnrecordedAsync(invoiceId);
        await SqlAsync("UPDATE booking.booking SET status = 'COMPLETED' WHERE id = $1", bookingId);

        // Lỗi phát sinh ở Booking sau khi Billing đã gửi cả hai câu lệnh ghi.
        await SqlAsync("""
            CREATE FUNCTION billing.test_fail_booking_paid() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.status = 'PAID' THEN
                    RAISE EXCEPTION 'Test simulated serialization failure' USING ERRCODE = '40001';
                END IF;
                RETURN NEW;
            END
            $$;
            CREATE TRIGGER test_fail_booking_paid BEFORE UPDATE ON booking.booking
            FOR EACH ROW EXECUTE FUNCTION billing.test_fail_booking_paid();
            """);
        try
        {
            await ExpectAsync(Post, paymentPath, ServiceUnavailable, desk, cashRequest, cashKey);
            await AssertUnrecordedAsync(invoiceId);
            Require(await SqlAsync("SELECT status FROM booking.booking WHERE id = $1", bookingId) is "COMPLETED",
                "A temporary Booking write failure leaves the booking COMPLETED.");
        }
        finally
        {
            await SqlAsync("DROP TRIGGER test_fail_booking_paid ON booking.booking; DROP FUNCTION billing.test_fail_booking_paid();");
        }
        var cashSubmissions = await SubmitConcurrentlyAsync("SELECT id FROM billing.invoice WHERE id = $1 FOR UPDATE", [invoiceId],
            () => SendAsync(Post, paymentPath, desk, cashRequest, cashKey));
        Require(cashSubmissions.Select(result => result.Status).Order().SequenceEqual([OK, Created]) &&
            cashSubmissions[0].Text == cashSubmissions[1].Text, "Concurrent retries return the same receipt and commit once.");
        var receipt = JsonSerializer.Deserialize<JsonElement>(cashSubmissions[0].Text);
        var payment = receipt.GetProperty("payment");
        S.PaymentId = Id(payment);
        Require(await SqlAsync($"SELECT collected_by_account_id = {DeskAccount} FROM billing.payment WHERE id = $1",
            S.PaymentId) is true, "The payment records the account that collected it.");
        Require(receipt.GetProperty("bookingStatus").GetString() == "PAID" &&
            receipt.GetProperty("invoice").GetProperty("status").GetString() == "PAID" &&
            receipt.GetProperty("invoice").GetProperty("paidAt").GetDateTime() == payment.GetProperty("paidAt").GetDateTime() &&
            payment.GetProperty("status").GetString() == "SUCCESS" && payment.GetProperty("amount").GetDecimal() == AmountDue &&
            payment.GetProperty("transactionReference").ValueKind == JsonValueKind.Null &&
            await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", invoiceId) is 1L &&
            (await ExpectAsync(Get, S.BookingPath, OK, desk)).GetProperty("status").GetString() == "PAID",
            "The receipt and persisted Booking, Invoice and Payment agree after commit.");
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest with { amount = AmountDue + 1m }, cashKey);
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest with { paymentMethod = "BANK_TRANSFER" }, cashKey);
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest, "a-different-cash-key");
        await ExpectAsync(Patch, discountPath, Conflict, manager, new { discountAmount = 0 });
        Require(Id(await ExpectAsync(Post, Invoices, OK, desk, new { bookingId })) == invoiceId,
            "Creation replays the active invoice after the booking is PAID.");

        var bankBooking = await BillableFixtureAsync();
        var bankInvoice = await ExpectAsync(Post, Invoices, Created, desk, new { bookingId = bankBooking });
        var bankInvoiceId = Id(bankInvoice);
        var bankPath = $"{Invoices}/{bankInvoiceId}/payments";
        var bankRequest = new { amount = bankInvoice.GetProperty("totalAmount").GetDecimal(), paymentMethod = "BANK_TRANSFER",
            transactionReference = "BANK-QR-001" };
        await ExpectAsync(Post, bankPath, Conflict, desk, cashRequest, cashKey);
        await AssertUnrecordedAsync(bankInvoiceId);
        var bankSubmissions = await SubmitConcurrentlyAsync("SELECT id FROM billing.invoice WHERE id = $1 FOR UPDATE", [bankInvoiceId],
            () => SendAsync(Post, bankPath, manager, bankRequest, "bank-key-1"),
            () => SendAsync(Post, bankPath, desk, bankRequest, "bank-key-2"));
        Require(bankSubmissions.Select(result => result.Status).Order().SequenceEqual([Created, Conflict]) &&
            await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", bankInvoiceId) is 1L,
            "Concurrent requests with different keys can settle the bank invoice only once.");
        var bankReceipt = JsonSerializer.Deserialize<JsonElement>(bankSubmissions.Single(result => result.Status == Created).Text);
        Require(bankReceipt.GetProperty("payment").GetProperty("transactionReference").GetString() == bankRequest.transactionReference
            && await SqlAsync("SELECT status FROM booking.booking WHERE id = $1", bankBooking) is "PAID",
            "The transfer reference is in the receipt and the bank booking is PAID.");

        var otherBooking = await BillableFixtureAsync();
        await SqlAsync("UPDATE booking.booking_details SET service_options_id = $1 WHERE booking_id = $2", long.MaxValue, otherBooking);
        await ExpectAsync(Post, Invoices, Conflict, desk, new { bookingId = otherBooking });
        await SqlAsync("UPDATE booking.booking_details SET service_options_id = $1 WHERE booking_id = $2", S.FirstOption, otherBooking);
        var otherInvoiceId = Id(await ExpectAsync(Post, Invoices, Created, desk, new { bookingId = otherBooking }));
        await ExpectAsync(Post, $"{Invoices}/{otherInvoiceId}/payments", Conflict, desk, bankRequest, "bank-key-3");
        await AssertUnrecordedAsync(otherInvoiceId);
        Require(await SqlAsync("SELECT status FROM booking.booking WHERE id = $1", otherBooking) is "COMPLETED",
            "A duplicate bank reference cannot settle another invoice or its booking.");
        Console.WriteLine("PASS BILL-03: cash, bank transfer, validation, atomic rollback, 503 retry, and conflicting keys/references.");
    });

    [Fact(Timeout = StepTimeout), Step(130)]
    public Task Billing_lookup_filters_and_detail() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, customer, bookingId) = (S.Manager, S.Desk, S.Customer, S.BookingId);
        var (invoiceId, firstInvoiceId, invoicePath) = (S.InvoiceId, S.FirstInvoiceId, S.InvoicePath);
        await ExpectAsync(Get, Invoices, Unauthorized);
        await ExpectAsync(Get, invoicePath, Forbidden, customer);
        await ExpectAsync(Get, $"{Invoices}/{long.MaxValue}", NotFound, manager);
        await ExpectAsync(Get, Invoices + "?status=3", BadRequest, desk);
        await ExpectAsync(Get, Invoices + "?pageSize=0", BadRequest, desk);
        await ExpectAsync(Get, Invoices + "?from=2026-10-02T00:00:00Z&to=2026-10-01T00:00:00Z", BadRequest, desk);
        var paged = await ExpectAsync(Get, $"{Invoices}?bookingId={bookingId}&pageSize=1", OK, desk);
        Require(Id(paged.GetProperty("items").EnumerateArray().Single()) == invoiceId &&
            paged.GetProperty("nextCursor").GetInt64() == invoiceId, "The first page has the newest invoice and a cursor.");
        var lastPage = await ExpectAsync(Get, $"{Invoices}?bookingId={bookingId}&pageSize=1&cursor={invoiceId}", OK, desk);
        Require(Id(lastPage.GetProperty("items").EnumerateArray().Single()) == firstInvoiceId &&
            lastPage.GetProperty("nextCursor").ValueKind == JsonValueKind.Null, "The next page has the cancelled invoice exactly once.");
        var createdAt = S.ReplacementCreatedAt;
        var dateFilter = $"from={createdAt:O}&to={createdAt.AddSeconds(1):O}";
        var matches = await ExpectAsync(Get, $"{Invoices}?bookingId={bookingId}&status=paid&{dateFilter}", OK, manager);
        Require(Id(matches.GetProperty("items").EnumerateArray().Single()) == invoiceId, "Booking, status and time filters compose.");
        var empty = await ExpectAsync(Get, $"{Invoices}?bookingId={bookingId}&status=paid&to={createdAt:O}", OK, desk);
        Require(empty.GetProperty("items").GetArrayLength() == 0, "The upper time boundary is exclusive.");
        var invoiceDetail = await ExpectAsync(Get, invoicePath, OK, desk);
        Require(invoiceDetail.GetProperty("discountAmount").GetDecimal() == DiscountAmount &&
            Id(invoiceDetail.GetProperty("payments").EnumerateArray().Single()) == S.PaymentId &&
            invoiceDetail.GetProperty("items")[0].GetProperty("unitPrice").GetDecimal() == OriginalPrice,
            "Invoice detail includes the persisted discount, item snapshot and receipt.");
        Console.WriteLine("PASS BILL-04: authorization, lookup, filters, cursor pagination, empty page, and printable detail.");
        Console.WriteLine("PASS E2E-01: create, confirm, assign, notify, complete, invoice and settle through HTTP.");
    });

    // D-16: hóa đơn 0 đồng được đóng ngay, không có khoản thu; Booking từ chối thì hoàn tác.
    private async Task FreeInvoicesCloseWithoutPaymentAsync()
    {
        var (manager, desk) = (S.Manager, S.Desk);
        var discountedBooking = await BillableFixtureAsync();
        var toDiscount = await ExpectAsync(Post, Invoices, Created, desk, new { bookingId = discountedBooking });
        var discountedId = Id(toDiscount);
        var fullDiscount = new { discountAmount = toDiscount.GetProperty("subtotal").GetDecimal() };
        var discountedPath = $"{Invoices}/{discountedId}";
        await SqlAsync("UPDATE booking.booking SET status = 'CONFIRMED' WHERE id = $1", discountedBooking);
        await ExpectAsync(Patch, discountedPath, Conflict, manager, fullDiscount);
        await AssertUnrecordedAsync(discountedId);
        Require(await SqlAsync("SELECT discount_amount = 0 FROM billing.invoice WHERE id = $1", discountedId) is true,
            "A refused closing also rolls back the discount.");
        await SqlAsync("UPDATE booking.booking SET status = 'COMPLETED' WHERE id = $1", discountedBooking);
        var closed = await ExpectAsync(Patch, discountedPath, OK, manager, fullDiscount);
        Require(closed.GetProperty("totalAmount").GetDecimal() == 0 && closed.GetProperty("status").GetString() == "PAID" &&
            closed.GetProperty("paidAt").ValueKind == JsonValueKind.String, "A full discount closes the invoice.");
        Require((await ExpectAsync(Patch, discountedPath, OK, manager, fullDiscount)).GetRawText() == closed.GetRawText(),
            "Repeating the full discount returns the closed invoice.");
        await ExpectAsync(Patch, discountedPath, Conflict, manager, new { discountAmount = 0 });
        await AssertFreeInvoiceAsync(discountedId, discountedBooking);

        var freeBooking = await BillableFixtureAsync();
        await SqlAsync("UPDATE booking.booking_details SET unit_price = 0 WHERE booking_id = $1", freeBooking);
        var free = await ExpectAsync(Post, Invoices, Created, desk, new { bookingId = freeBooking });
        Require(free.GetProperty("status").GetString() == "PAID", "An invoice for a free service is created already closed.");
        Require(Id(await ExpectAsync(Post, Invoices, OK, desk, new { bookingId = freeBooking })) == Id(free),
            "Creating the free invoice again returns the same invoice.");
        await AssertFreeInvoiceAsync(Id(free), freeBooking);

        // Hóa đơn 0 đồng bị kẹt từ trước bản sửa được đóng khi gửi lại yêu cầu lập hóa đơn.
        var stuckBooking = await BillableFixtureAsync();
        var stuckId = Id(await ExpectAsync(Post, Invoices, Created, desk, new { bookingId = stuckBooking }));
        await SqlAsync("UPDATE billing.invoice SET discount_amount = subtotal, total_amount = 0 WHERE id = $1", stuckId);
        Require((await ExpectAsync(Post, Invoices, OK, desk, new { bookingId = stuckBooking }))
            .GetProperty("status").GetString() == "PAID", "An existing unpaid free invoice is closed on retry.");
        await AssertFreeInvoiceAsync(stuckId, stuckBooking);
    }

    private async Task AssertFreeInvoiceAsync(long invoiceId, long bookingId)
        => Require(await SqlAsync("SELECT status = 'PAID' AND paid_at IS NOT NULL FROM billing.invoice WHERE id = $1", invoiceId) is true &&
            await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", invoiceId) is 0L &&
            await SqlAsync("SELECT status FROM booking.booking WHERE id = $1", bookingId) is "PAID",
            "A free invoice and its booking are PAID without a payment row.");

    private async Task AssertUnrecordedAsync(long id)
    {
        Require(await SqlAsync("SELECT status = 'UNPAID' AND paid_at IS NULL FROM billing.invoice WHERE id = $1", id) is true &&
            await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", id) is 0L,
            "Failed payment rolled back both Invoice and Payment.");
    }

    // Booking một dịch vụ được đưa thẳng sang COMPLETED và đã bàn giao, sẵn sàng lập hóa đơn.
    private async Task<long> BillableFixtureAsync()
    {
        var id = Id(await ExpectAsync(Post, Bookings, Created, S.Desk, S.BookingBody with { ServiceOptionIds = [S.FirstOption] }));
        await SqlAsync("UPDATE booking.booking_details SET status = 'COMPLETED' WHERE booking_id = $1", id);
        await SqlAsync("""
            UPDATE booking.booking SET status = 'COMPLETED', sessions_created_at = now(),
            handed_off_detail_ids = ARRAY(SELECT id FROM booking.booking_details WHERE booking_id = $1)
            WHERE id = $1
            """, id);
        return id;
    }
}
