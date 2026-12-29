// Hai request ghi chồng lên nhau phải cho kết quả như chạy lần lượt (D-28); chạy trên PostgreSQL thật.
using System.Net;
using System.Text.Json;
using PetSpa.SharedKernel.Domain;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Hai yêu cầu ghi chồng lên nhau: yêu cầu đến sau phải thấy kết quả của yêu cầu trước (D-28).
// Mỗi test tự tạo dữ liệu riêng nên chạy theo thứ tự nào cũng được.
[Collection(ServerCollection.Name)]
public sealed class ConcurrencyTests(ServerFixture server)
{
    private const int TestTimeout = 60 * 1000;
    private const string Bookings = "/api/bookings";
    private const string Invoices = "/api/invoices";
    private const string Sessions = "/api/service-sessions";
    private const string Shifts = "/api/staff-shifts";
    private const decimal Price = 100_000m;

    private static int sequence;
    private static string? managerToken;
    private static (long Id, string Token)? worker;

    // 09:00 giờ Việt Nam, ba ngày sau hôm nay.
    private static readonly DateOnly WorkDate = BusinessTime.Today.AddDays(3);
    private static readonly DateTime Start = BusinessTime.ToUtc(WorkDate, new TimeOnly(9, 0));

    [Fact(Timeout = TestTimeout)]
    public Task Two_payments_settle_an_invoice_once() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var invoice = await InvoiceAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("SELECT id FROM billing.invoice WHERE id = $1 FOR UPDATE", [invoice],
            () => PayAsync(manager, invoice, "CASH"), () => PayAsync(manager, invoice, "BANK_TRANSFER"));

        RequireStatuses(results, Created, Conflict);
        Require(await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", invoice) is 1L,
            "Only one payment is stored.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_discount_and_a_payment_do_not_overlap() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var invoice = await InvoiceAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("SELECT id FROM billing.invoice WHERE id = $1 FOR UPDATE", [invoice],
            () => PayAsync(manager, invoice, "CASH"),
            () => SendAsync(Patch, $"{Invoices}/{invoice}", manager, new { discountAmount = 10_000m }));

        RequireOneSuccess(results);
        Require(await SqlAsync("""
            SELECT i.total_amount = COALESCE(sum(p.amount), i.total_amount) FROM billing.invoice i
            LEFT JOIN billing.payment p ON p.invoice_id = i.id WHERE i.id = $1 GROUP BY i.total_amount
            """, invoice) is true, "The amount collected equals the invoice total.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task Repeated_handoff_returns_the_same_sessions() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var booking = await CheckedInBookingAsync(manager);
        var room = await RoomAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("SELECT id FROM booking.booking WHERE id = $1 FOR UPDATE", [booking.Id],
            () => HandOffAsync(manager, booking, room), () => HandOffAsync(manager, booking, room));

        RequireStatuses(results, OK, Created);
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE booking_details_id = $1", booking.DetailId) is 1L,
            "One group of sessions is stored.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task Check_in_and_cancellation_do_not_overlap() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var booking = await PendingBookingAsync(manager);
        var path = $"{Bookings}/{booking.Id}";
        var results = await server.SubmitConcurrentlyAsync("SELECT id FROM booking.booking WHERE id = $1 FOR UPDATE", [booking.Id],
            () => SendAsync(Patch, path, manager, new { status = "confirmed" }), () => SendAsync(Delete, path, manager));

        RequireOneSuccess(results);
        Require(await SqlAsync("""
            SELECT (b.status, d.status) IN (('CONFIRMED', 'ASSIGNED'), ('CANCELLED', 'CANCELLED'))
            FROM booking.booking b JOIN booking.booking_details d ON d.booking_id = b.id WHERE b.id = $1
            """, booking.Id) is true, "The booking and its services agree on the outcome.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task Overlapping_shifts_are_stored_once() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var staff = await StaffAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.staff_shift IN SHARE MODE", [],
            () => ShiftAsync(manager, staff, 9, 12), () => ShiftAsync(manager, staff, 10, 13));

        RequireStatuses(results, Created, Conflict);
        Require(await SqlAsync("SELECT count(*) FROM operation.staff_shift WHERE staff_id = $1", staff) is 1L,
            "One shift is stored.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task One_room_takes_one_booking_at_a_time() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var room = await RoomAsync(manager);
        var first = await CheckedInBookingAsync(manager);
        var second = await CheckedInBookingAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.service_session IN SHARE MODE", [],
            () => HandOffAsync(manager, first, room), () => HandOffAsync(manager, second, room));

        RequireStatuses(results, Created, Conflict);
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE room_id = $1", room) is 1L,
            "The room holds one session in that time slot.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task One_employee_takes_one_session_at_a_time() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var staff = await StaffAsync(manager);
        RequireStatus(await ShiftAsync(manager, staff, 9, 12), Created);
        var first = await SessionAsync(manager);
        var second = await SessionAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.staff_assignment IN SHARE MODE", [],
            () => AssignAsync(manager, first, staff), () => AssignAsync(manager, second, staff));

        RequireStatuses(results, Created, Conflict);
        Require(await SqlAsync("SELECT count(*) FROM operation.staff_assignment WHERE staff_id = $1", staff) is 1L,
            "The employee has one session in that time slot.");
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_shift_is_not_cancelled_while_work_is_assigned_to_it() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var staff = await StaffAsync(manager);
        var shift = Id(Json(await ShiftAsync(manager, staff, 9, 12)));
        var session = await SessionAsync(manager);
        var results = await server.SubmitConcurrentlyAsync(
            "LOCK TABLE operation.staff_assignment, operation.staff_shift IN SHARE MODE", [],
            () => AssignAsync(manager, session, staff),
            () => SendAsync(Delete, $"{Shifts}/{shift}", manager));

        RequireOneSuccess(results);
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_session_does_not_start_while_its_assignment_is_revoked() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var worker = await WorkerAsync(manager);
        var session = await SessionAsync(manager);
        var assignment = await AssignBySqlAsync(session, worker.Id);
        var results = await server.SubmitConcurrentlyAsync(
            "LOCK TABLE operation.service_session, operation.staff_assignment IN SHARE MODE", [],
            () => SendAsync(Patch, $"{Sessions}/{session}", worker.Token, new { status = "IN_PROGRESS" }),
            () => SendAsync(Delete, $"{Sessions}/{session}/assignments/{assignment}", manager));

        RequireOneSuccess(results);
    });

    [Fact(Timeout = TestTimeout)]
    public Task One_room_runs_one_session_at_a_time() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var worker = await WorkerAsync(manager);
        var room = await RoomAsync(manager);
        var first = await SessionAsync(manager, room);
        var second = await SessionAsync(manager, room, hour: 10);
        await AssignBySqlAsync(first, worker.Id);
        await AssignBySqlAsync(second, worker.Id);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.service_session IN SHARE MODE", [],
            () => SendAsync(Patch, $"{Sessions}/{first}", worker.Token, new { status = "IN_PROGRESS" }),
            () => SendAsync(Patch, $"{Sessions}/{second}", worker.Token, new { status = "IN_PROGRESS" }));

        RequireStatuses(results, OK, Conflict);
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_room_under_maintenance_takes_no_booking() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var room = await RoomAsync(manager);
        var booking = await CheckedInBookingAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.service_session, operation.room IN SHARE MODE", [],
            () => HandOffAsync(manager, booking, room),
            () => SendAsync(Patch, $"/api/rooms/{room}", manager, new { status = "MAINTENANCE" }));

        RequireOneSuccess(results);
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_deactivated_employee_gets_no_shift() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var staff = await StaffAsync(manager);
        var results = await server.SubmitConcurrentlyAsync("LOCK TABLE operation.staff, operation.staff_shift IN SHARE MODE", [],
            () => ShiftAsync(manager, staff, 9, 12), () => SendAsync(Delete, $"/api/staff/{staff}", manager));

        RequireOneSuccess(results);
    });

    [Fact(Timeout = TestTimeout)]
    public Task A_moved_session_does_not_double_book_its_employee() => RunAsync(TestContext.Current.CancellationToken, async manager =>
    {
        var staff = await StaffAsync(manager);
        RequireStatus(await ShiftAsync(manager, staff, 9, 12), Created);
        var moved = await SessionAsync(manager);
        var other = await SessionAsync(manager, hour: 10);
        RequireStatus(await AssignAsync(manager, moved, staff), Created);
        var results = await server.SubmitConcurrentlyAsync(
            "LOCK TABLE operation.service_session, operation.staff_assignment IN SHARE MODE", [],
            () => SendAsync(Patch, $"{Sessions}/{moved}", manager,
                new { expectedStartAt = Start.AddHours(1), expectedFinishAt = Start.AddHours(2) }),
            () => AssignAsync(manager, other, staff));

        RequireOneSuccess(results);
    });

    // Admin bị vô hiệu hóa qua hai đường: tắt tài khoản (Auth) và vô hiệu hóa hồ sơ (Operation). Thử mọi cặp.
    [Fact(Timeout = TestTimeout)]
    public Task Two_admins_cannot_remove_each_other() => RunAsync(TestContext.Current.CancellationToken, async _ =>
    {
        const string seedAdmin = "0900000001";
        var (firstId, firstToken) = await AdminAsync();
        var (secondId, secondToken) = await AdminAsync();
        await SqlAsync("UPDATE petspa_auth.accounts SET is_enabled = false WHERE login_phone = $1", seedAdmin);
        try
        {
            foreach (var (firstByProfile, secondByProfile) in new[] { (false, false), (true, true), (false, true) })
            {
                var results = await server.SubmitConcurrentlyAsync(
                    "LOCK TABLE petspa_auth.accounts, operation.staff IN SHARE MODE", [],
                    () => RemoveAdminAsync(firstToken, secondId, firstByProfile),
                    () => RemoveAdminAsync(secondToken, firstId, secondByProfile));

                RequireOneSuccess(results);
                Require(await SqlAsync("""
                    SELECT count(*) FROM petspa_auth.accounts a JOIN operation.staff s ON s.id = a.staff_id
                    WHERE s.role = 'ADMIN' AND s.status = 'ACTIVE' AND a.is_enabled
                    """) is 1L, "One admin can still sign in.");
                await RestoreAdminsAsync(firstId, secondId);
            }
        }
        finally
        {
            // Trả lại đúng một admin mẫu cho kịch bản chính.
            await SqlAsync("UPDATE petspa_auth.accounts SET is_enabled = login_phone = $1 WHERE staff_id = ANY($2) OR login_phone = $1",
                seedAdmin, new[] { firstId, secondId });
            await SqlAsync("UPDATE operation.staff SET status = 'INACTIVE' WHERE id = ANY($1)", new[] { firstId, secondId });
        }
    });

    private Task RunAsync(CancellationToken cancellationToken, Func<string, Task> body)
        => server.RunIndependentAsync(cancellationToken, async () =>
        {
            managerToken ??= (await server.Api.LoginAsync("0900000002", ServerFixture.Password, "manager", server.Token)).Token;
            await body(managerToken);
        });

    private Task<(HttpStatusCode Status, string Text)> SendAsync(HttpMethod method, string path, string token, object? body = null)
        => server.Api.SendAsync(method, path, token, body, server.Token);

    private async Task<long> CreateAsync(string token, string path, object body)
        => Id(await server.Api.ExpectAsync(Post, path, Created, token, body, server.Token));

    private Task<object?> SqlAsync(string sql, params object[] values) => server.SqlAsync(sql, values);

    private Task<(HttpStatusCode Status, string Text)> PayAsync(string manager, long invoice, string method)
        => SendAsync(Post, $"{Invoices}/{invoice}/payments", manager, new { amount = Price, paymentMethod = method });

    private Task<(HttpStatusCode Status, string Text)> ShiftAsync(string manager, long staffId, int from, int to)
        => SendAsync(Post, Shifts, manager, new ShiftRequest(staffId, WorkDate, new TimeOnly(from, 0), new TimeOnly(to, 0)));

    private Task<(HttpStatusCode Status, string Text)> HandOffAsync(string manager, TestBooking booking, long roomId, int hour = 9)
    {
        var expectedStartAt = Start.AddHours(hour - 9);
        return SendAsync(Post, Sessions, manager, new
        {
            bookingId = booking.Id,
            items = new[] { new { bookingDetailId = booking.DetailId, roomId, expectedStartAt, expectedFinishAt = expectedStartAt.AddHours(1) } }
        });
    }

    private Task<(HttpStatusCode Status, string Text)> AssignAsync(string manager, long sessionId, long staffId)
        => SendAsync(Post, $"{Sessions}/{sessionId}/assignments", manager, new { staffId });

    // Phân công thẳng trong DB, không cần ca làm; dùng khi test chỉ quan tâm việc bắt đầu phiên.
    private async Task<long> AssignBySqlAsync(long sessionId, long staffId)
        => (long)(await SqlAsync(
            "INSERT INTO operation.staff_assignment (service_session_id, staff_id) VALUES ($1, $2) RETURNING id", sessionId, staffId))!;

    private Task<(HttpStatusCode Status, string Text)> RemoveAdminAsync(string token, long staffId, bool byProfile)
        => byProfile
            ? SendAsync(Delete, $"/api/staff/{staffId}", token)
            : SendAsync(Patch, $"/api/auth/staff-accounts/{staffId}", token, new { isEnabled = false });

    private Task<long> RoomAsync(string manager)
        => CreateAsync(manager, "/api/rooms", new { roomName = $"Concurrency room {Next()}", roomType = "BATH" });

    private async Task<long> StaffAsync(string manager)
    {
        var phone = NextPhone();
        return await CreateAsync(manager, "/api/staff", new
        {
            fullName = "Concurrency groomer", gender = "OTHER", email = $"{phone}@example.test", phone,
            position = "Groomer", role = "STAFF", status = "ACTIVE"
        });
    }

    // Lịch một dịch vụ cho khách, thú cưng và danh mục mới.
    private async Task<TestBooking> PendingBookingAsync(string manager)
    {
        var customer = await CreateAsync(manager, "/api/customers", new { fullName = "Concurrency owner", phone = NextPhone() });
        var pet = await CreateAsync(manager, $"/api/customers/{customer}/pets", new { name = "Rex", species = "DOG", weight = 5, height = 20 });
        var category = await CreateAsync(manager, "/api/categories", new { name = $"Concurrency {Next()}" });
        var service = await CreateAsync(manager, $"/api/categories/{category}/services", new { serviceName = "Bath" });
        var option = await CreateAsync(manager, $"/api/services/{service}/options",
            new { unitPrice = Price, species = "DOG", minWeight = 1, maxWeight = 10, durationMinutes = 60 });
        var booking = await server.Api.ExpectAsync(Post, Bookings, Created, manager,
            new BookingRequest(customer, pet, Start, [option]), server.Token);
        return new(Id(booking), Id(booking.GetProperty("services")[0]));
    }

    private async Task<TestBooking> CheckedInBookingAsync(string manager)
    {
        var booking = await PendingBookingAsync(manager);
        await server.Api.ExpectAsync(Patch, $"{Bookings}/{booking.Id}", OK, manager, new { status = "confirmed" }, server.Token);
        return booking;
    }

    // Phiên WAITING một giờ, bắt đầu lúc `hour` giờ; không chỉ định phòng thì tạo phòng mới.
    private async Task<long> SessionAsync(string manager, long? roomId = null, int hour = 9)
    {
        var booking = await CheckedInBookingAsync(manager);
        var handoff = await HandOffAsync(manager, booking, roomId ?? await RoomAsync(manager), hour);
        RequireStatus(handoff, Created);
        return Id(Json(handoff).GetProperty("sessions")[0]);
    }

    // Hóa đơn UNPAID của một lịch đã chốt.
    private async Task<long> InvoiceAsync(string manager)
    {
        var booking = await PendingBookingAsync(manager);
        await SqlAsync("UPDATE booking.booking_details SET status = 'COMPLETED', handed_off_at = now() WHERE id = $1", booking.DetailId);
        await SqlAsync("UPDATE booking.booking SET status = 'COMPLETED', sessions_created_at = now() WHERE id = $1", booking.Id);
        return await CreateAsync(manager, Invoices, new { bookingId = booking.Id });
    }

    // Nhân viên có tài khoản, đăng nhập một lần cho cả lớp để không chạm giới hạn đăng nhập.
    private async Task<(long Id, string Token)> WorkerAsync(string manager)
    {
        if (worker is null)
        {
            var id = await StaffAsync(manager);
            await server.Api.ExpectAsync(Post, "/api/auth/staff-accounts", Created, manager,
                new { staffId = id, password = ServerFixture.Password }, server.Token);
            var phone = (string)(await SqlAsync("SELECT phone FROM operation.staff WHERE id = $1", id))!;
            worker = (id, (await server.Api.LoginAsync(phone, ServerFixture.Password, "staff", server.Token)).Token);
        }
        return worker.Value;
    }

    // Tạo admin bằng SQL vì API không cho ai cấp vai trò admin.
    private async Task<(long Id, string Token)> AdminAsync()
    {
        var phone = NextPhone();
        await SqlAsync("""
            WITH profile AS (
                INSERT INTO operation.staff (fullname, gender, email, phone, position, role, status)
                VALUES ('Concurrency admin', 'OTHER', $1 || '@example.test', $1, 'Admin', 'ADMIN', 'ACTIVE') RETURNING id
            )
            INSERT INTO petspa_auth.accounts (login_phone, password_hash, staff_id, token_version)
            SELECT $1, (SELECT password_hash FROM petspa_auth.accounts WHERE login_phone = '0900000002'), id, 0 FROM profile
            """, phone);
        var (token, id) = await server.Api.LoginAsync(phone, ServerFixture.Password, "admin", server.Token);
        return (id, token);
    }

    // Bật lại hai admin và giữ token đang dùng còn hiệu lực cho lượt sau.
    private async Task RestoreAdminsAsync(params long[] ids)
    {
        await SqlAsync("UPDATE petspa_auth.accounts SET is_enabled = true, token_version = 0 WHERE staff_id = ANY($1)", ids);
        await SqlAsync("UPDATE operation.staff SET status = 'ACTIVE', access_stamp = '00000000-0000-0000-0000-000000000000' WHERE id = ANY($1)", ids);
    }

    private static int Next() => Interlocked.Increment(ref sequence);

    private static string NextPhone() => $"09111{Next():D5}";

    private static JsonElement Json((HttpStatusCode Status, string Text) result) => JsonSerializer.Deserialize<JsonElement>(result.Text);

    private static void RequireStatus((HttpStatusCode Status, string Text) result, HttpStatusCode expected)
        => Require(result.Status == expected, $"Expected {expected}, got {result.Status}. {result.Text}");

    private static void RequireOneSuccess((HttpStatusCode Status, string Text)[] results)
        => Require(results.Count(result => (int)result.Status < 300) == 1,
            $"Exactly one of the two requests succeeds, got {results[0].Status}/{results[1].Status}. {results[0].Text} {results[1].Text}");

    private static void RequireStatuses((HttpStatusCode Status, string Text)[] results, params HttpStatusCode[] expected)
        => Require(results.Select(result => result.Status).Order().SequenceEqual(expected.Order()),
            $"Expected {string.Join('/', expected)}, got {results[0].Status}/{results[1].Status}. {results[0].Text} {results[1].Text}");

    private sealed record TestBooking(long Id, long DetailId);
}
