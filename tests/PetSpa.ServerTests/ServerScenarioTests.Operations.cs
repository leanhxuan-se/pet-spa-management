using System.Text.Json;
using PetSpa.Modules.Operation.Application.Abstractions;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Use case Operation: phòng, nhân viên, ca làm, bàn giao phiên dịch vụ, phân công, thông báo, polling bằng ETag,
// lịch trống và hoàn tất phiên cùng Booking.
public sealed partial class ServerScenarioTests
{
    private const string StaffShifts = "/api/staff-shifts";
    private static readonly TimeOnly ShiftStart = new(9, 0);
    private static readonly TimeOnly ShiftEnd = new(12, 0);

    // Ca sáng của nhân viên mẫu vào ngày của booking chính.
    private ShiftRequest MorningShift => new(S.StaffId, DateOnly.FromDateTime(S.Start), ShiftStart, ShiftEnd);

    [Fact(Timeout = StepTimeout), Step(60)]
    public Task Operations_rooms_and_role_matrix() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, admin, staff, customer) = (S.Manager, S.Desk, S.Admin, S.Staff, S.Customer);
        // Tạo phòng trả 201 kèm đúng phòng vừa tạo, không trả cả danh sách.
        var room = await ExpectAsync(Post, "/api/rooms", Created, manager, new { roomName = "Bath room", roomType = "BATH" });
        Require(room.ValueKind == JsonValueKind.Object && room.GetProperty("roomName").GetString() == "Bath room",
            "Creating a room returns the created room.");
        var roomId = S.RoomId = Id(room);
        var reserveRoomId = S.ReserveRoomId = Id(await ExpectAsync(Post, "/api/rooms", Created, manager,
            new { roomName = "Reserve room", roomType = "BATH" }));
        Require(reserveRoomId != roomId, "Each created room has its own id.");
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms", OK, desk), reserveRoomId), "Desk can list rooms.");
        // Phân trang cursor: trang 1 có nextCursor, trang 2 khác trang 1, cursor tự chế bị từ chối.
        var firstRoomPage = await ExpectAsync(Get, "/api/rooms?pageSize=1", OK, desk);
        var nextRoomCursor = firstRoomPage.GetProperty("nextCursor").GetString();
        Require(firstRoomPage.GetProperty("items").GetArrayLength() == 1 && nextRoomCursor is not null,
            "A one-item room page links to the next page.");
        var secondRoomPage = await ExpectAsync(Get, $"/api/rooms?pageSize=1&cursor={Uri.EscapeDataString(nextRoomCursor!)}", OK, desk);
        Require(Id(secondRoomPage.GetProperty("items")[0]) != Id(firstRoomPage.GetProperty("items")[0]),
            "The second room page continues after the first.");
        await ExpectAsync(Get, "/api/rooms?cursor=not-a-cursor", BadRequest, desk);
        await ExpectAsync(Get, "/api/rooms?pageSize=101", BadRequest, desk);
        // Route số ít cũ đã gỡ.
        await ExpectAsync(Get, "/api/room", NotFound, desk);
        // Phòng trả về có trạng thái; đọc được một phòng theo mã và 201 trỏ tới route đó.
        Require(room.GetProperty("status").GetString() == "AVAILABLE", "A new room is AVAILABLE and the response says so.");
        var readRoom = await ExpectAsync(Get, $"/api/rooms/{roomId}", OK, desk);
        Require(Id(readRoom) == roomId && readRoom.GetProperty("roomName").GetString() == "Bath room",
            "GET /api/rooms/{id} returns the room.");
        await ExpectAsync(Get, "/api/rooms/999999999", NotFound, desk);
        using (var created = await server.Api.SendForResponseAsync(Post, "/api/rooms", manager,
            new { roomName = "  Spare room  ", roomType = "DRY" }, server.Token))
        {
            Require(created.StatusCode == Created && created.Headers.Location is { } location &&
                location.ToString().EndsWith($"/api/rooms/{Id(JsonSerializer.Deserialize<JsonElement>(
                    await created.Content.ReadAsStringAsync(server.Token)))}"),
                "Creating a room returns a Location header pointing at GET /api/rooms/{id}.");
        }
        Require((await ExpectAsync(Get, "/api/rooms?pageSize=100", OK, desk)).GetProperty("items").EnumerateArray()
            .Any(item => item.GetProperty("roomName").GetString() == "Spare room"), "Room names are trimmed before saving.");
        // Dữ liệu phòng không hợp lệ trả 400, tên trùng trả 409; không bao giờ là 503.
        await ExpectAsync(Post, "/api/rooms", Conflict, manager, new { roomName = "Bath room", roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", Conflict, manager, new { roomName = " Bath room ", roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", BadRequest, manager, new { roomName = "   ", roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", BadRequest, manager, new { roomName = (string?)null, roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", BadRequest, manager, new { roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", BadRequest, manager, new { roomName = new string('x', 101), roomType = "BATH" });
        await ExpectAsync(Post, "/api/rooms", BadRequest, manager, new { roomName = "Long type room", roomType = new string('x', 51) });
        await ExpectAsync(Patch, $"/api/rooms/{roomId}", BadRequest, manager, new { roomName = "" });
        await ExpectAsync(Patch, $"/api/rooms/{roomId}", BadRequest, manager, new { roomName = new string('x', 101) });
        await ExpectAsync(Patch, $"/api/rooms/{roomId}", Conflict, manager, new { roomName = "Reserve room" });
        Console.WriteLine("PASS OPS-01 rooms: input is validated (400), duplicate names return 409, GET by id and Location work.");
        // Ma trận quyền: ghi phòng chỉ quản lý (OPS-01); admin quản trị nhân sự nhưng không làm nghiệp vụ quầy (D-06).
        await ExpectAsync(Post, "/api/rooms", Forbidden, desk, new { roomName = "Desk room", roomType = "BATH" });
        await ExpectAsync(Patch, $"/api/rooms/{reserveRoomId}", Forbidden, desk, new { status = "MAINTENANCE" });
        foreach (var (path, token) in new[]
        {
            ("/api/rooms", customer), ("/api/rooms", admin), (Bookings, admin), (Invoices, admin),
            ("/api/service-sessions/current", admin), ("/api/service-sessions/current", customer),
            ("/api/staff/available", staff), ("/api/staff-shifts", desk), ("/api/me/notifications", customer)
        })
            await ExpectAsync(Get, path, Forbidden, token);
        await ExpectAsync(Get, "/api/staff", OK, admin);
        await ExpectAsync(Get, "/api/staff-shifts", OK, admin);
        Console.WriteLine("PASS API authorization: room writes, admin scope and staff-only routes follow the role matrix.");
        await ExpectAsync(Patch, $"/api/rooms/{reserveRoomId}", BadRequest, manager, new { });
        Require((await ExpectAsync(Patch, $"/api/rooms/{reserveRoomId}", OK, manager, new { status = "MAINTENANCE" }))
            .GetProperty("status").GetString() == "MAINTENANCE", "Updating the status returns the new status.");
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/unavailable", OK, desk), reserveRoomId),
            "Maintenance makes the reserve room unavailable now.");
        var renamedRoom = await ExpectAsync(Patch, $"/api/rooms/{reserveRoomId}", OK, manager, new { roomName = "Backup room", status = "AVAILABLE" });
        Require(Id(renamedRoom) == reserveRoomId && renamedRoom.GetProperty("roomName").GetString() == "Backup room" &&
            renamedRoom.GetProperty("roomType").GetString() == "BATH", "Updating a room returns the updated room and keeps unsent fields.");
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/available", OK, desk), reserveRoomId),
            "The room is available again after maintenance.");
    });

    [Fact(Timeout = StepTimeout), Step(70)]
    public Task Operations_staff_and_shifts() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, staff, customer, staffId) = (S.Manager, S.Desk, S.Staff, S.Customer, S.StaffId);
        var reserveStaff = await ExpectAsync(Post, "/api/staff", Created, manager, new
        {
            fullName = "Reserve groomer", gender = "OTHER", email = "reserve@example.test", phone = "0900000016",
            position = "Groomer", role = "STAFF", status = "ACTIVE"
        });
        var reserveStaffId = S.ReserveStaffId = Id(reserveStaff);
        Require(ContainsId(await ExpectAsync(Get, "/api/staff", OK, manager), reserveStaffId) &&
            Id(await ExpectAsync(Get, $"/api/staff/{reserveStaffId}", OK, manager)) == reserveStaffId,
            "The manager can list and open the new staff profile.");
        await ExpectAsync(Patch, $"/api/staff/{reserveStaffId}", BadRequest, manager, new { });
        await ExpectAsync(Patch, $"/api/staff/{reserveStaffId}", OK, manager, new { position = "Senior groomer", note = "Temporary note" });
        var keptNote = await ExpectAsync(Patch, $"/api/staff/{reserveStaffId}", OK, manager, new { position = "Senior groomer" });
        Require(keptNote.GetProperty("note").GetString() == "Temporary note", "Omitting note keeps the staff note.");
        var clearedNote = await ExpectAsync(Patch, $"/api/staff/{reserveStaffId}", OK, manager, new { note = (string?)null });
        Require(clearedNote.GetProperty("note").ValueKind == System.Text.Json.JsonValueKind.Null,
            "Sending note: null clears the staff note.");
        Console.WriteLine("PASS PATCH rooms/staff: empty body returns 400; staff note is kept when omitted and cleared by null.");
        var shiftRequest = MorningShift;
        var shiftDate = shiftRequest.ShiftDate;
        var shiftSubmissions = await SubmitConcurrentlyAsync("LOCK TABLE operation.staff_shift IN SHARE MODE", [],
            () => SendAsync(Post, StaffShifts, manager, shiftRequest));
        Require(shiftSubmissions.Select(result => result.Status).Order().SequenceEqual([Created, Conflict]),
            "Concurrent overlapping shifts must return one 201 and one 409.");
        Require(await SqlAsync("SELECT count(*) FROM operation.staff_shift WHERE staff_id = $1 AND shift_date = $2", staffId, shiftDate) is 1L,
            "Concurrent shift requests committed exactly one shift.");
        var shift = JsonSerializer.Deserialize<JsonElement>(shiftSubmissions.Single(result => result.Status == Created).Text);
        Require(shift.GetProperty("staffId").GetInt64() == staffId && shift.GetProperty("status").GetString() == "SCHEDULED",
            "The shift endpoint returns the assigned staff and initial status.");
        var reserveShift = await ExpectAsync(Post, StaffShifts, Created, manager,
            shiftRequest with { StaffId = reserveStaffId, ShiftDate = DateOnly.FromDateTime(DateTime.UtcNow) });
        var spareShift = await ExpectAsync(Post, StaffShifts, Created, manager,
            shiftRequest with { ShiftDate = shiftDate.AddDays(1) });
        var sparePath = $"{StaffShifts}/{Id(spareShift)}";
        await ExpectAsync(Patch, sparePath, BadRequest, manager, new { });
        await ExpectAsync(Patch, sparePath, BadRequest, manager, new { shiftDate = shiftDate.AddDays(2), status = "WORKING" });
        await ExpectAsync(Patch, sparePath, Forbidden, desk, new { shiftDate = shiftDate.AddDays(2) });
        await ExpectAsync(Patch, sparePath, OK, manager, new { shiftDate = shiftDate.AddDays(2) });
        await ExpectAsync(Delete, sparePath, NoContent, manager);
        var cancelledShifts = await ExpectAsync(Get,
            $"{StaffShifts}?date={shiftDate.AddDays(2):yyyy-MM-dd}&staffId={staffId}&status=CANCELLED", OK, manager);
        Require(Id(cancelledShifts.GetProperty("items").EnumerateArray().Single()) == Id(spareShift),
            "An edited and cancelled shift remains visible under its new date and status.");
        const string myStaffShifts = "/api/me/staff-shifts";
        await ExpectAsync(Get, myStaffShifts, Unauthorized);
        await ExpectAsync(Get, myStaffShifts, Forbidden, customer);
        Require((await ExpectAsync(Get, myStaffShifts, OK, desk)).GetArrayLength() == 0,
            "A staff account without shifts receives an empty array.");
        var myShifts = await ExpectAsync(Get, $"{myStaffShifts}?staffId={reserveStaffId}&pageSize=1", OK, staff);
        Require(myShifts.EnumerateArray().Select(Id).SequenceEqual([Id(spareShift), Id(shift)]) &&
            myShifts[0].GetProperty("status").GetString() == "CANCELLED",
            "Staff see all of their own shifts in date order, including cancelled shifts, regardless of query parameters.");
        Console.WriteLine("PASS API Operation: personal shift history and ownership.");
        await ExpectAsync(Get, StaffShifts + "?pageSize=1", Forbidden, desk);
        var shiftsPage = await ExpectAsync(Get, StaffShifts + "?pageSize=1", OK, manager);
        var shiftsCursor = Uri.EscapeDataString(shiftsPage.GetProperty("nextCursor").GetString()!);
        var nextShiftsPage = await ExpectAsync(Get, StaffShifts + "?pageSize=1&cursor=" + shiftsCursor, OK, manager);
        Require(Id(shiftsPage.GetProperty("items")[0]) != Id(nextShiftsPage.GetProperty("items")[0]),
            "Shift listing resumes after the first page.");
        var reserveShiftPath = $"{StaffShifts}/{Id(reserveShift)}";
        await ExpectAsync(Patch, reserveShiftPath, Forbidden, staff, new { status = "WORKING" });
        Require((await ExpectAsync(Patch, reserveShiftPath, OK, manager, new { status = "WORKING" })).GetProperty("status").GetString() == "WORKING" &&
            ContainsId(await ExpectAsync(Get, "/api/staff/available", OK, desk), reserveStaffId),
            "Starting a shift makes its unassigned employee available now.");
        Require((await ExpectAsync(Patch, reserveShiftPath, OK, manager, new { status = "COMPLETED" })).GetProperty("status").GetString() == "COMPLETED",
            "Finishing a working shift records completion.");
        await ExpectAsync(Post, StaffShifts, Created, manager,
            shiftRequest with { StaffId = reserveStaffId, StartTime = ShiftEnd, EndTime = ShiftEnd.AddHours(2) });
        var shifts = Integrations.GetRequiredService<IStaffShiftRepository>();
        Require(await shifts.HasOverlappingShiftAsync(staffId, shiftDate, ShiftStart, ShiftStart.AddHours(1), null, server.Token) &&
            !await shifts.HasOverlappingShiftAsync(staffId, shiftDate, ShiftEnd, ShiftEnd.AddHours(1), null, server.Token),
            "The Operation repository finds a persisted overlap and accepts an adjacent interval.");
        Console.WriteLine("PASS Integration Operation: PostgreSQL shift overlap and adjacent intervals.");
    });

    [Fact(Timeout = StepTimeout), Step(80)]
    public Task Operations_handoff_assignments_and_notifications() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, staff, staffId) = (S.Manager, S.Desk, S.Staff, S.StaffId);
        var (bookingId, bookingPath, start, roomId, reserveRoomId) = (S.BookingId, S.BookingPath, S.Start, S.RoomId, S.ReserveRoomId);
        var (firstDetail, secondDetail, firstOption, reserveStaffId) = (S.FirstDetail, S.SecondDetail, S.FirstOption, S.ReserveStaffId);
        var firstSlot = new { bookingDetailId = firstDetail, roomId, expectedStartAt = start, expectedFinishAt = start.AddHours(1) };
        var secondSlot = new { bookingDetailId = secondDetail, roomId, expectedStartAt = start.AddHours(1), expectedFinishAt = start.AddHours(2) };
        await ExpectAsync(Post, Sessions, Conflict, manager, new
        {
            bookingId, items = new[] { firstSlot, secondSlot with { expectedStartAt = start.AddMinutes(30) } }
        });
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE booking_id = $1", bookingId) is 0L &&
            await SqlAsync("SELECT sessions_created_at IS NULL FROM booking.booking WHERE id = $1", bookingId) is true,
            "Rejected handoff leaves no sessions or booking handoff marker in PostgreSQL.");

        var handoff = new { bookingId, items = new[] { firstSlot, secondSlot } };
        var submissions = await SubmitConcurrentlyAsync("SELECT id FROM booking.booking WHERE id = $1 FOR UPDATE", [bookingId],
            () => SendAsync(Post, Sessions, manager, handoff));
        Require(submissions.Select(result => result.Status).Order().SequenceEqual([OK, Created]),
            $"Concurrent handoff should create and return one group, got {submissions[0].Status}/{submissions[1].Status}.");
        var createdSessions = JsonSerializer.Deserialize<JsonElement>(submissions[0].Text).GetProperty("sessions");
        var replayedSessions = JsonSerializer.Deserialize<JsonElement>(submissions[1].Text).GetProperty("sessions");
        Require(createdSessions.GetArrayLength() == 2 && createdSessions.EnumerateArray().Select(Id).Order()
            .SequenceEqual(replayedSessions.EnumerateArray().Select(Id).Order()), "Handoff replay returns the original two session IDs.");
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE booking_id = $1", bookingId) is 2L,
            "Concurrent requests committed exactly one group of two sessions.");
        Console.WriteLine("PASS Concurrency: registration, overlapping shifts, and overlapping handoff commit once.");
        var firstSession = S.FirstSession =
            $"{Sessions}/{Id(createdSessions.EnumerateArray().Single(s => s.GetProperty("bookingDetailId").GetInt64() == firstDetail))}";
        var secondSession = S.SecondSession =
            $"{Sessions}/{Id(createdSessions.EnumerateArray().Single(s => s.GetProperty("bookingDetailId").GetInt64() == secondDetail))}";
        await ExpectAsync(Patch, bookingPath, Conflict, desk, new { serviceOptionIds = new[] { firstOption } });
        await ExpectAsync(Delete, bookingPath, Conflict, desk);
        await ExpectAsync(Patch, firstSession, Forbidden, staff, new { status = "IN_PROGRESS" });
        var firstAssignment = await ExpectAsync(Post, firstSession + "/assignments", Created, manager, new { staffId });
        var assignmentId = S.AssignmentId = Id(firstAssignment);
        Require(Id(await ExpectAsync(Post, firstSession + "/assignments", OK, manager, new { staffId })) == assignmentId &&
            firstAssignment.GetProperty("notificationId").GetInt64() > 0, "Assignment retry keeps the original assignment and notification.");
        var secondStart = start.AddHours(3);
        var secondEnd = secondStart.AddHours(1);
        await ExpectAsync(Patch, secondSession, Forbidden, staff, new { roomId = reserveRoomId });
        await ExpectAsync(Patch, secondSession, BadRequest, desk, new { roomId = reserveRoomId, status = "IN_PROGRESS" });
        Require((await ExpectAsync(Patch, secondSession, OK, desk,
            new { roomId = reserveRoomId, expectedStartAt = secondStart, expectedFinishAt = secondEnd }))
            .GetProperty("roomId").GetInt64() == reserveRoomId, "A waiting session can move to another room and time.");
        await ExpectAsync(Post, StaffShifts, Created, manager,
            MorningShift with { StartTime = ShiftEnd, EndTime = ShiftEnd.AddHours(2) });
        var secondAssignment = Id(await ExpectAsync(Post, secondSession + "/assignments", Created, manager, new { staffId }));
        var reassigned = await ExpectAsync(Patch, $"{secondSession}/assignments/{secondAssignment}", OK, desk, new { staffId = reserveStaffId });
        Require(Id(reassigned) != secondAssignment && reassigned.GetProperty("staffId").GetInt64() == reserveStaffId &&
            reassigned.GetProperty("notificationId").GetInt64() > 0, "Reassignment replaces the assignee and notifies the replacement.");
        var revokePath = $"{secondSession}/assignments/{Id(reassigned)}";
        await ExpectAsync(Delete, revokePath, NoContent, desk);
        await ExpectAsync(Delete, revokePath, NoContent, desk);
        await ExpectAsync(Delete, $"/api/staff/{reserveStaffId}", NoContent, manager);
        Require((await ExpectAsync(Get, $"/api/staff/{reserveStaffId}", OK, manager)).GetProperty("status").GetString() == "INACTIVE",
            "Deactivation preserves the staff profile.");
        var reminderPath = firstSession + "/notifications";
        var reminder = await ExpectAsync(Post, reminderPath, Created, desk, new { assignmentId }, "reminder-for-e2e");
        var reminderId = S.ReminderId = Id(reminder);
        Require(Id(await ExpectAsync(Post, reminderPath, OK, desk, new { assignmentId }, "reminder-for-e2e")) == reminderId,
            "A repeated reminder key returns the same notification.");
        Require((await ExpectAsync(Get, "/api/me/service-sessions", OK, staff)).EnumerateArray()
            .Any(session => firstSession == $"{Sessions}/{session.GetProperty("serviceSessionId").GetInt64()}"),
            "The assigned staff sees the session.");
        var notifications = await ExpectAsync(Get, "/api/me/notifications", OK, staff);
        Require(notifications.GetProperty("items").EnumerateArray().Any(item =>
            item.GetProperty("type").GetString() == "ASSIGNED" && item.GetProperty("staffAssignmentId").GetInt64() == assignmentId) &&
            ContainsId(notifications.GetProperty("items"), reminderId), "The assigned staff sees the assignment and reminder.");
        await ExpectAsync(Get, firstSession, OK, staff);
    });

    // Polling có điều kiện: cùng ETag thì 304 không body; thông báo đổi thì 200 với ETag mới.
    [Fact(Timeout = StepTimeout), Step(85)]
    public Task Operations_notification_polling_with_ETag() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (desk, staff, reminderId) = (S.Desk, S.Staff, S.ReminderId);
        var (firstPoll, pollTag, _) = await ConditionalGetAsync("/api/me/notifications", staff, null);
        var (unchangedPoll, _, unchangedBody) = await ConditionalGetAsync("/api/me/notifications", staff, pollTag);
        Require(firstPoll == OK && pollTag is not null && unchangedPoll == NotModified && unchangedBody.Length == 0,
            $"Unchanged notifications should return 304 for the same ETag, got {firstPoll}/{unchangedPoll}.");
        await ExpectAsync(Patch, $"/api/me/notifications/{reminderId}", Forbidden, desk, new { isRead = true });
        await ExpectAsync(Patch, $"/api/me/notifications/{reminderId}", BadRequest, staff, new { isRead = false });
        await ExpectAsync(Patch, $"/api/me/notifications/{reminderId}", NoContent, staff, new { isRead = true });
        Require((await ExpectAsync(Get, "/api/me/notifications", OK, staff)).GetProperty("items")
            .EnumerateArray().Single(item => Id(item) == reminderId).GetProperty("isRead").GetBoolean(),
            "The intended recipient can mark the reminder as read.");
        var (changedPoll, changedTag, _) = await ConditionalGetAsync("/api/me/notifications", staff, pollTag);
        Require(changedPoll == OK && changedTag is not null && changedTag != pollTag,
            "Marking a notification as read changes the ETag so the next poll returns the new list.");
        Console.WriteLine("PASS API polling: ETag returns 304 while notifications are unchanged.");
    });

    [Fact(Timeout = StepTimeout), Step(90)]
    public Task Operations_availability_rollback_and_completion() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, staff, staffId) = (S.Manager, S.Desk, S.Staff, S.StaffId);
        var (bookingId, start, roomId, firstSession, secondSession) = (S.BookingId, S.Start, S.RoomId, S.FirstSession, S.SecondSession);
        var firstRange = Range(start, start.AddHours(1));
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/unavailable" + firstRange, OK, manager), roomId) &&
            ContainsId(await ExpectAsync(Get, "/api/staff/unavailable" + firstRange, OK, manager), staffId) &&
            ContainsId(await ExpectAsync(Get, "/api/staff/available" + Range(start.AddHours(1), start.AddHours(2)), OK, manager), staffId),
            "Room and staff availability reflects real assignments, including adjacent intervals.");
        await ExpectAsync(Get, $"/api/rooms/available?startTime={start:O}", BadRequest, manager);
        Console.WriteLine("PASS API Operation: shifts, handoff, permissions, and availability validation.");

        // Tạo tình trạng Booking từ chối cập nhật để kiểm tra rollback của Operation.
        await SqlAsync("UPDATE booking.booking SET status = 'PENDING' WHERE id = $1", bookingId);
        await ExpectAsync(Patch, firstSession, Conflict, staff, new { status = "IN_PROGRESS" });
        var waiting = await ExpectAsync(Get, firstSession, OK, manager);
        Require(waiting.GetProperty("status").GetString() == "WAITING" && waiting.GetProperty("startedAt").ValueKind == JsonValueKind.Null,
            "Booking rejection rolls back the Operation state and start time.");
        await SqlAsync("UPDATE booking.booking SET status = 'CONFIRMED' WHERE id = $1", bookingId);
        await ExpectAsync(Patch, firstSession, OK, staff, new { status = "IN_PROGRESS" });
        Require(ContainsId(await ExpectAsync(Get, "/api/staff/unavailable", OK, desk), staffId),
            "The assigned employee performing a session is busy now.");
        await ExpectAsync(Patch, firstSession, OK, staff, new { status = "COMPLETED" });
        await ExpectAsync(Delete, secondSession, NoContent, manager);
        var readyToComplete = await ExpectAsync(Get, CurrentSessions, OK, desk);
        Require(readyToComplete.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCompleteBooking").GetBoolean()),
            "Operation exposes the finished service group before Booking is completed.");
        var completed = await ExpectAsync(Patch, S.BookingPath, OK, desk, new { status = "completed" });
        Require(completed.GetProperty("status").GetString() == "COMPLETED" &&
            Detail(completed, S.FirstOption).GetProperty("status").GetString() == "COMPLETED" &&
            Detail(completed, S.SecondOption).GetProperty("status").GetString() == "CANCELLED",
            "Completing and cancelling the Operation sessions updates both Booking details.");
        Console.WriteLine("PASS Operation and Booking: handoff, availability, rollback, and completion.");
        Console.WriteLine("PASS OPS-01 to OPS-18 and OPS-20 to OPS-22: rooms, staff, shifts, sessions, assignments and notifications.");
    });

    private const string CurrentSessions = Sessions + "/current";
}

// Body của POST /api/staff-shifts.
internal sealed record ShiftRequest(long StaffId, DateOnly ShiftDate, TimeOnly StartTime, TimeOnly EndTime);
