using System.Text.Json;
using Npgsql;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.SharedKernel.Application.Abstractions;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.ServerTests;

// Use case Booking: kiểm tra request, tạo lịch, giữ giá, chuyển trạng thái, ràng buộc PostgreSQL, bàn giao trong transaction,
// sửa dịch vụ và thông tin liên hệ, tìm kiếm, phân trang và hủy lịch.
public sealed partial class ServerScenarioTests
{
    [Fact(Timeout = StepTimeout), Step(40)]
    public Task Bookings_validation_creation_and_status() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (desk, manager, staff, customer) = (S.Desk, S.Manager, S.Staff, S.Customer);
        var (serviceId, firstOption, secondOption) = (S.ServiceId, S.FirstOption, S.SecondOption);
        // 9:00 giờ Việt Nam, hai ngày tới (BusinessTime, D-12).
        var start = S.Start = BusinessTime.ToUtc(BusinessTime.Today.AddDays(2), new TimeOnly(9, 0));
        var bookingBody = S.BookingBody = new BookingRequest(S.CustomerId, S.PetId, start, [firstOption, secondOption]);
        await ExpectAsync(Post, Bookings, Forbidden, customer, bookingBody);
        await ExpectAsync(Post, Bookings, BadRequest, desk, bookingBody with { ServiceOptionIds = [firstOption, firstOption] });
        // Giai đoạn 3: trường ngoài hợp đồng, giờ hẹn quá khứ và tùy chọn không khớp loài/cân nặng (BR-GEN-06, BR-RES-05).
        var unknownField = await SendAsync(Post, "/api/categories", manager, new { name = "Unknown field", colour = "red" });
        Require(unknownField.Status == BadRequest, $"Unknown JSON members should return 400, got {(int)unknownField.Status}.");
        var unknownProblem = JsonSerializer.Deserialize<JsonElement>(unknownField.Text);
        RequireProblem(unknownProblem, 400, "ValidationFailed", "Unknown JSON member");
        Require(unknownProblem.GetProperty("errors").TryGetProperty("colour", out _), "The 400 names the unknown member.");
        var pastBooking = await SendAsync(Post, Bookings, desk, bookingBody with { BookingTime = DateTime.UtcNow.AddHours(-2) });
        Require(pastBooking.Status == BadRequest &&
            JsonSerializer.Deserialize<JsonElement>(pastBooking.Text).GetProperty("errors").TryGetProperty("bookingTime", out _),
            $"A booking in the past should be rejected on bookingTime, got {(int)pastBooking.Status}: {pastBooking.Text}");
        var catOption = Id(await ExpectAsync(Post, OptionsPath, Created, manager,
            new { unitPrice = 90_000, species = "CAT", durationMinutes = 30 }));
        var heavyDogOption = Id(await ExpectAsync(Post, OptionsPath, Created, manager,
            new { unitPrice = 200_000, species = "DOG", minWeight = 10, maxWeight = 40, durationMinutes = 60 }));
        foreach (var unfit in new[] { catOption, heavyDogOption })
        {
            var mismatch = await SendAsync(Post, Bookings, desk, bookingBody with { ServiceOptionIds = [firstOption, unfit] });
            Require(mismatch.Status == BadRequest && mismatch.Text.Contains(unfit.ToString()),
                $"Option {unfit} does not fit a 4 kg dog and should be rejected, got {(int)mismatch.Status}: {mismatch.Text}");
            await ExpectAsync(Delete, $"{OptionsPath}/{unfit}", NoContent, manager);
        }
        Console.WriteLine("PASS Validation: unknown members, past booking time and species/weight fit are rejected.");
        var booked = await ExpectAsync(Post, Bookings, Created, desk, bookingBody);
        var bookingId = S.BookingId = Id(booked);
        var bookingPath = S.BookingPath;
        var statusPath = bookingPath;
        await ExpectAsync(Post, Invoices, Unauthorized, body: new { bookingId });
        await ExpectAsync(Post, Invoices, Forbidden, staff, new { bookingId });
        await ExpectAsync(Post, Invoices, Forbidden, customer, new { bookingId });
        await ExpectAsync(Post, Invoices, BadRequest, desk, new { bookingId = 0 });
        await ExpectAsync(Post, Invoices, NotFound, desk, new { bookingId = long.MaxValue });
        await ExpectAsync(Post, Invoices, Conflict, desk, new { bookingId });
        Require(booked.GetProperty("status").GetString() == "PENDING", "New booking starts in PENDING.");
        S.FirstDetail = Id(Detail(booked, firstOption));
        S.SecondDetail = Id(Detail(booked, secondOption));
        await ExpectAsync(Patch, $"{OptionsPath}/{firstOption}", OK, manager, new { unitPrice = 170_000 });
        Require(Detail(await ExpectAsync(Get, bookingPath, OK, customer), firstOption).GetProperty("unitPrice").GetDecimal() == OriginalPrice,
            "The booking preserves the price captured before the Resource price change.");
        await ExpectAsync(Patch, statusPath, BadRequest, desk, new { status = "confirmed", unknownField = true });
        await ExpectAsync(Patch, statusPath, BadRequest, desk, new { });
        await ExpectAsync(Patch, statusPath, BadRequest, desk, new { status = "paid" });
        await ExpectAsync(Patch, statusPath, OK, desk, new { status = "confirmed" });
        await ExpectAsync(Patch, statusPath, Conflict, desk, new { status = "completed" });
        Console.WriteLine("PASS API Booking: request shape, roles, price snapshot, and status transitions.");
    });

    [Fact(Timeout = StepTimeout), Step(50)]
    public Task Bookings_database_constraints() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (db, token) = (server.Database, server.Token);
        await DatabaseFixture.ExpectConstraintAsync(db, token, PostgresErrorCodes.UniqueViolation, "IX_accounts_login_phone", """
            INSERT INTO petspa_auth.accounts (login_phone, password_hash, customer_id)
            VALUES ($1, 'constraint-test', $2)
            """, CustomerPhone, S.OtherId);
        await DatabaseFixture.ExpectConstraintAsync(db, token, PostgresErrorCodes.ForeignKeyViolation, "fk_booking_detail_booking", """
            INSERT INTO booking.booking_details (booking_id, service_options_id, unit_price)
            VALUES ($1, $2, 100000)
            """, long.MaxValue, S.FirstOption);
        await DatabaseFixture.ExpectConstraintAsync(db, token, PostgresErrorCodes.CheckViolation, "ck_booking_details_unit_price", """
            UPDATE booking.booking_details SET unit_price = -1 WHERE id = $1
            """, S.FirstDetail);
        Console.WriteLine("PASS Database: duplicate logins, orphan details, and negative prices fail PostgreSQL constraints.");
    });

    [Fact(Timeout = StepTimeout), Step(55)]
    public Task Bookings_handoff_joins_caller_transaction() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (bookingId, firstDetail, secondDetail) = (S.BookingId, S.FirstDetail, S.SecondDetail);
        await using (var scope = server.App.Services.CreateAsyncScope())
        await using (var transaction = await server.Database.BeginTransactionAsync(server.Token))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IBookingModule>();
            var candidate = await provider.GetHandoffCandidateAsync(bookingId, transaction, server.Token);
            Require(candidate is { Status: ResultStatus.Success, Value: { } value } &&
                value.Details.Select(detail => detail.BookingDetailId).ToHashSet().SetEquals([firstDetail, secondDetail]),
                "Booking exposes the persisted details in the caller's transaction.");
            var marked = await provider.MarkSessionsCreatedAsync(bookingId, [firstDetail, secondDetail], transaction, server.Token);
            Require(marked.Status == ResultStatus.Success, "The real Booking contract saves the handoff marker.");
            await transaction.RollbackAsync(server.Token);
        }
        Require(await SqlAsync("SELECT sessions_created_at IS NULL FROM booking.booking WHERE id = $1", bookingId) is true,
            "Rolling back the caller's transaction also rolls back the Booking handoff marker.");
        Console.WriteLine("PASS Integration Booking: handoff participates in the caller's PostgreSQL transaction.");
    });

    // Chạy sau phần Billing như kịch bản gốc: dùng phòng do bước Operation tạo để thử báo sự cố cả nhóm phiên.
    [Fact(Timeout = StepTimeout), Step(140)]
    public Task Bookings_edit_search_and_cancel() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (desk, firstOption, start) = (S.Desk, S.FirstOption, S.Start);
        var editedBooking = Id(await ExpectAsync(Post, Bookings, Created, desk, S.BookingBody));
        var editedPath = $"{Bookings}/{editedBooking}";
        var retainedDetail = Id(Detail(await ExpectAsync(Get, editedPath, OK, desk), firstOption));
        var editedServices = await ExpectAsync(Patch, editedPath, OK, desk, new { serviceOptionIds = new[] { firstOption } });
        Require(editedServices.GetProperty("services").GetArrayLength() == 1 && Id(Detail(editedServices, firstOption)) == retainedDetail,
            "Service replacement preserves the selected booking detail.");
        var rescheduled = start.AddDays(2);
        const string alternateContact = "0900000015";
        var edited = await ExpectAsync(Patch, editedPath, OK, desk, new
        {
            bookingTime = rescheduled, contactName = "Alternate contact", contactPhone = alternateContact, note = "Rescheduled"
        });
        Require(edited.GetProperty("bookingTime").GetDateTime() == rescheduled &&
            edited.GetProperty("contactPhone").GetString() == alternateContact && edited.GetProperty("note").GetString() == "Rescheduled",
            "The receptionist can reschedule and update contact details before check-in.");
        var bookingSearch = await ExpectAsync(Get,
            $"{Bookings}?date={rescheduled:yyyy-MM-dd}&status=PENDING&customerId={S.CustomerId}&contactPhone={alternateContact}", OK, desk);
        Require(Id(bookingSearch.GetProperty("items").EnumerateArray().Single()) == editedBooking,
            "Booking search combines date, status, customer and saved contact phone.");
        var bookingPage = await ExpectAsync(Get, Bookings + "?pageSize=1", OK, desk);
        var bookingCursor = Uri.EscapeDataString(bookingPage.GetProperty("nextCursor").GetString()!);
        var nextBookingPage = await ExpectAsync(Get, Bookings + "?pageSize=1&cursor=" + bookingCursor, OK, desk);
        Require(Id(bookingPage.GetProperty("items")[0]) != Id(nextBookingPage.GetProperty("items")[0]),
            "The next booking page resumes after the first without duplicating the previous entry.");
        // Route số ít cũ đã gỡ.
        await ExpectAsync(Patch, $"/api/booking/{editedBooking}", NotFound, desk, new { status = "confirmed" });
        // Hủy lịch chỉ khi PENDING (D-24); hủy lặp lại vẫn trả 204 và giữ lịch sử.
        var pendingBooking = Id(await ExpectAsync(Post, Bookings, Created, desk, S.BookingBody));
        var pendingPath = $"{Bookings}/{pendingBooking}";
        await ExpectAsync(Delete, pendingPath, NoContent, desk);
        await ExpectAsync(Delete, pendingPath, NoContent, desk);
        Require((await ExpectAsync(Get, pendingPath, OK, desk)).GetProperty("status").GetString() == "CANCELLED",
            "A pending booking can be cancelled and keeps its history.");
        Require(await SqlAsync($"SELECT cancelled_by_account_id = {DeskAccount} FROM booking.booking WHERE id = $1",
            pendingBooking) is true, "The booking records the account that cancelled it.");

        await ExpectAsync(Patch, $"{Bookings}/{editedBooking}", OK, desk, new { status = "confirmed" });
        // Sau check-in: không hủy lịch, không bỏ dịch vụ; dịch vụ không làm được thì báo sự cố trên phiên.
        await ExpectAsync(Delete, editedPath, Conflict, desk);
        await ExpectAsync(Patch, editedPath, Conflict, desk, new { serviceOptionIds = new[] { S.SecondOption } });
        var incidentGroup = await ExpectAsync(Post, Sessions, Created, desk, new
        {
            bookingId = editedBooking, items = new[] { new { bookingDetailId = retainedDetail, roomId = S.RoomId,
                expectedStartAt = rescheduled, expectedFinishAt = rescheduled.AddHours(1) } }
        });
        var incidentSession = $"{Sessions}/{Id(incidentGroup.GetProperty("sessions").EnumerateArray().Single())}";
        await ExpectAsync(Delete, editedPath, Conflict, desk);
        await ExpectAsync(Post, incidentSession + "/incident", OK, desk, new { reason = "The pet is too stressed to continue." });
        var stopped = await ExpectAsync(Patch, editedPath, OK, desk, new { status = "completed" });
        Require(stopped.GetProperty("status").GetString() == "COMPLETED" &&
            Detail(stopped, firstOption).GetProperty("status").GetString() == "INTERRUPTED",
            "A checked-in booking whose only service stopped for an incident is closed instead of cancelled.");
        await ExpectAsync(Delete, editedPath, Conflict, desk);
        await ExpectAsync(Post, Invoices, Conflict, desk, new { bookingId = editedBooking });
        Require((await ExpectAsync(Get, Sessions + "/current", OK, desk)).GetProperty("items").EnumerateArray()
            .All(group => group.GetProperty("bookingId").GetInt64() != editedBooking),
            "A closed booking without completed services leaves the work queue.");
        Console.WriteLine("PASS BOOK-01 to BOOK-07: creation, service and metadata edits, cancellation, search, status and pagination.");
    });
}
