using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using PetSpa.Modules.Billing.Contracts;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Resource.Contracts;
using PetSpa.SharedKernel.Application.Authentication;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;

// Kịch bản API đầy đủ chạy trên PostgreSQL thật: từ đăng nhập, khách, danh mục, booking, vận hành đến hóa đơn (E2E-01).
// Các bước dùng chung dữ liệu do bước trước tạo (mã khách, booking, phiên, hóa đơn), nên được chạy tuần tự trong một test.
internal static class ServerScenario
{
    internal static async Task RunAsync(string connection)
    {
        const string password = "PetSpa-server-tests-only!234";
        const string managerPhone = "0900000002";
        const string customerPhone = "0900000011";
        const string customers = "/api/customers";
        const string bookings = "/api/bookings";
        const string sessions = "/api/service-sessions";
        const string invoices = "/api/invoices";

        const string testApplication = "petspa-server-api-tests";
        var serverConnection = new NpgsqlConnectionStringBuilder(connection) { ApplicationName = testApplication };
        await using var app = PetSpaApplication.Build(CreateServerBuilder(serverConnection.ConnectionString));
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await DatabaseFixture.PrepareAsync(app.Services, db, password);
        using var client = await StartClientAsync(app);

        // Mọi tuyến đã đăng ký phải cho phép ẩn danh có chủ đích hoặc dùng chính sách có tên (không RequireRole, không lambda).
        var unnamedRoutes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null &&
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>() is var rules &&
                (rules.Count == 0 || rules.Any(rule => string.IsNullOrEmpty(rule.Policy) || rule.Roles is not null)))
            .Select(endpoint => endpoint.DisplayName)
            .ToList();
        Require(unnamedRoutes.Count == 0, $"Routes without a named policy: {string.Join(", ", unnamedRoutes)}");
        Console.WriteLine("PASS API authorization: every route is anonymous by intent or uses a named policy.");

        var health = await ExpectAsync(Get, "/health", OK);
        Require(health.GetProperty("status").GetString() == "ok", "Health reports liveness.");
        Require((await SendAsync(Get, "/health/ready")).Status == OK, "Readiness succeeds with a working PostgreSQL connection.");
        await ExpectAsync(Get, customers, Unauthorized);
        Console.WriteLine("PASS API: health payload and protected routes on the production pipeline.");
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = managerPhone, password = "wrong-password" });
        await ExpectAsync(Post, "/api/auth/login", BadRequest, body: new { phone = managerPhone, password, role = "admin" });

        const string managerHash = "SELECT password_hash FROM petspa_auth.accounts WHERE login_phone = '0900000002'";
        var oldHash = (string?)await SqlAsync(managerHash);
        var (manager, _) = await LoginAsync(managerPhone, "manager");
        Require(oldHash is not null && await SqlAsync(managerHash) is string hash && hash != oldHash,
            "Successful login upgrades the legacy password hash in PostgreSQL.");
        var (admin, adminId) = await LoginAsync("0900000001", "admin");
        var (desk, _) = await LoginAsync("0900000003", "receptionist");
        var (staff, staffId) = await LoginAsync("0900000004", "staff");
        await TestDatabaseOutageAsync(manager);
        await ExpectAsync(Patch, $"/api/auth/staff-accounts/{adminId}", Conflict, admin, new { isEnabled = false });
        await using var integrationScope = app.Services.CreateAsyncScope();
        var integrations = integrationScope.ServiceProvider;
        var accountGuard = integrations.GetRequiredService<IStaffAccountGuard>();
        Require(!await accountGuard.CanDeactivateAdminAsync(adminId, default) &&
            await accountGuard.CanDeactivateAdminAsync(staffId, default),
            "The Auth guard combines persisted accounts with Operation roles and protects the last enabled administrator.");
        Console.WriteLine("PASS Integration Auth: enabled account and staff profile guard.");
        Console.WriteLine("PASS API Auth: login response, malformed input, and last-admin protection.");

        var invalidCustomer = await SendAsync(Post, customers, desk, new { fullName = " ", phone = "123" });
        Require(invalidCustomer.Status == UnprocessableEntity,
            $"Invalid Customer profile should return 422, got {(int)invalidCustomer.Status}: {invalidCustomer.Text}");
        var validationProblem = JsonSerializer.Deserialize<JsonElement>(invalidCustomer.Text);
        RequireProblem(validationProblem, 422, "Unprocessable", "Customer validation");
        var validationErrors = validationProblem.GetProperty("errors");
        Require(validationErrors.GetProperty("FullName").GetArrayLength() > 0 &&
            validationErrors.GetProperty("Phone").GetArrayLength() > 0, "Customer returns validation errors for both fields.");
        var missingCustomer = await SendAsync(Get, $"{customers}/987654321", desk);
        Require(missingCustomer.Status == NotFound, $"Missing customer should return 404, got {(int)missingCustomer.Status}.");
        RequireProblem(JsonSerializer.Deserialize<JsonElement>(missingCustomer.Text), 404, "ResourceNotFound", "Customer not found");
        var anonymous = await SendAsync(Get, customers);
        RequireProblem(JsonSerializer.Deserialize<JsonElement>(anonymous.Text), 401, "Unauthorized", "Anonymous access");
        Console.WriteLine("PASS API errors: validation, not found and unauthorized responses share the ProblemDetails format.");
        var customerId = Id(await ExpectAsync(Post, customers, Created, desk, new { fullName = "Pet owner", phone = customerPhone }));
        var otherId = Id(await ExpectAsync(Post, customers, Created, desk, new { fullName = "Other owner", phone = "0900000012" }));
        var petId = Id(await ExpectAsync(Post, $"{customers}/{customerId}/pets", Created, desk,
            new { customerId = customerId, name = "Pixel", species = "DOG", weight = 4, height = 25 }));
        var activation = await ExpectAsync(Post, $"/api/auth/customers/{customerId}/activation", OK, desk);
        var activationToken = activation.GetProperty("activationToken").GetString();
        await ExpectAsync(Post, "/api/auth/register", BadRequest,
            body: new { phone = "0900000012", password, activationToken });
        var registration = new { phone = customerPhone, password, activationToken };
        var registrations = await Task.WhenAll(
            SendAsync(Post, "/api/auth/register", body: registration), SendAsync(Post, "/api/auth/register", body: registration));
        Require(registrations.Select(result => result.Status).Order().SequenceEqual([Created, Conflict]),
            $"Concurrent activation should create one account and reject the replay, got {registrations[0].Status}/{registrations[1].Status}.");
        Require(await SqlAsync("SELECT count(*) FROM petspa_auth.accounts WHERE customer_id = $1", customerId) is 1L,
            "Concurrent registration persists exactly one account for the customer.");
        var (customer, accountId) = await LoginAsync(customerPhone, "customer");
        Require(accountId == customerId, "Activation links the new account to the existing customer.");
        var customerProfile = await ExpectAsync(Get, $"{customers}/{customerId}", OK, customer);
        Require(Id(customerProfile) == customerId && customerProfile.GetProperty("fullName").GetString() == "Pet owner",
            "The Customer endpoint returns the requested profile and name.");
        await ExpectAsync(Get, $"{customers}/{otherId}", Forbidden, customer);
        Require(Id(await ExpectAsync(Get, $"/api/pets/{petId}", OK, customer)) == petId,
            "The owner can retrieve the pet created through the API.");
        var customerContract = integrations.GetRequiredService<ICustomerModule>();
        var ownerAndPet = await customerContract.GetBookingCustomerAsync(customerId, petId);
        Require(ownerAndPet is { Species: "DOG", WeightKg: 4m } &&
            ownerAndPet.CustomerId == customerId && ownerAndPet.PetId == petId &&
            await customerContract.GetBookingCustomerAsync(otherId, petId) is null,
            "Customer's PostgreSQL contract returns the correct owner and pet and rejects a mismatched owner.");
        Require(ContainsId(await ExpectAsync(Get, customers, OK, desk), customerId) &&
            ContainsId(await ExpectAsync(Get, $"{customers}/{customerId}/pets", OK, customer), petId),
            "The receptionist opens the customer list and the signed-in owner opens their own pets.");
        var profilePath = $"{customers}/{customerId}";
        await ExpectAsync(Put, profilePath, Forbidden, customer, new { status = "INACTIVE" });
        Require((await ExpectAsync(Put, profilePath, OK, customer, new { fullName = "Pet owner updated" }))
            .GetProperty("fullName").GetString() == "Pet owner updated", "The customer can update their own profile.");
        var petPath = $"/api/pets/{petId}";
        await ExpectAsync(Put, petPath, Forbidden, customer, new { name = "Forbidden change", specialNote = (string?)null });
        Require((await ExpectAsync(Put, petPath, OK, desk, new { name = "Pixel updated" }))
            .GetProperty("name").GetString() == "Pixel updated", "The receptionist can edit the pet profile.");
        await ExpectAsync(Put, petPath + "/special-note", Forbidden, customer, new { specialNote = "Forbidden note" });
        // BR-CUS-08, BR-OPS-11: chỉ lễ tân ghi specialNote; quản lý vẫn sửa được các trường khác của thú cưng.
        await ExpectAsync(Put, petPath + "/special-note", Forbidden, staff, new { specialNote = "Staff role probe" });
        await ExpectAsync(Put, petPath + "/special-note", Forbidden, manager, new { specialNote = "Manager note" });
        await ExpectAsync(Put, petPath, Forbidden, manager, new { name = "Manager edit", specialNote = (string?)null });
        Require((await ExpectAsync(Put, petPath, OK, manager, new { name = "Pixel updated" }))
            .GetProperty("name").GetString() == "Pixel updated", "The manager can edit pet fields other than the care note.");
        await ExpectAsync(Post, $"{customers}/{otherId}/pets", Forbidden, manager,
            new { customerId = otherId, name = "Noted pet", species = "CAT", specialNote = (string?)null });
        Require(await SqlAsync("SELECT count(*) FROM customer.pet WHERE name = 'Noted pet'") is 0L,
            "A forbidden care note stops pet creation before anything is saved.");
        Require((await ExpectAsync(Put, petPath + "/special-note", OK, desk, new { specialNote = "Sensitive skin" }))
            .GetProperty("specialNote").GetString() == "Sensitive skin" &&
            (await ExpectAsync(Get, petPath, OK, customer)).GetProperty("specialNote").GetString() == "Sensitive skin",
            "The receptionist's care note is visible to the pet owner.");
        Console.WriteLine("PASS AUTH-01, CUS-01 to CUS-04, CUS-06: unified login, activation, profile and pet flows.");
        Console.WriteLine("PASS Integration Customer: owner and pet join for Booking.");
        Console.WriteLine("PASS API Customer: create validation, own profile and pet, and cross-owner denial.");
        Console.WriteLine("PASS Auth and Customer: activation, login, ownership, and last-admin protection.");

        const decimal originalPrice = 100_000.25m;
        await ExpectAsync(Post, "/api/categories", BadRequest, manager, new { name = " " });
        var categoryId = Id(await ExpectAsync(Post, "/api/categories", Created, manager, new { name = "Grooming" }));
        var publicCategories = await ExpectAsync(Get, "/api/categories", OK);
        Require(ContainsId(publicCategories, categoryId), "The public catalog includes the category saved by the manager.");
        await ExpectAsync(Post, "/api/categories", Forbidden, customer, new { name = "Restricted category" });
        var serviceId = Id(await ExpectAsync(Post, "/api/services", Created, manager,
            new { categoryId, serviceName = "Bath", description = "Bath services" }));
        object Option(decimal unitPrice, int durationMinutes) => new
            { serviceId, unitPrice, species = "DOG", minWeight = 1, maxWeight = 10, durationMinutes };
        var firstOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, Option(originalPrice, 30)));
        var secondOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, Option(150_000, 60)));
        var catalogCategory = await ExpectAsync(Get, $"/api/categories/{categoryId}", OK);
        Require(Id(catalogCategory) == categoryId && catalogCategory.GetProperty("name").GetString() == "Grooming",
            "The public catalog returns the saved category payload.");
        var resourceContract = integrations.GetRequiredService<IResourceModule>();
        var activeOptions = await resourceContract.GetActiveServiceOptionsAsync([firstOption, long.MaxValue], default);
        Require(activeOptions.Single() is { UnitPrice: originalPrice, DurationMinutes: 30 } active && active.Id == firstOption,
            "The Resource contract reads the active price and duration and ignores unknown options.");
        await ExpectAsync(Put, $"/api/categories/{categoryId}", OK, manager, new { name = "Grooming", status = "INACTIVE" });
        Require((await resourceContract.GetActiveServiceOptionsAsync([firstOption], default)).Count == 0 &&
            (await resourceContract.GetServiceOptionDescriptionsAsync([firstOption], default)).Single().Id == firstOption,
            "An inactive parent hides its option for new bookings but keeps the description for old bookings.");
        await ExpectAsync(Put, $"/api/categories/{categoryId}", OK, manager, new { name = "Grooming", status = "ACTIVE" });
        Require(ContainsId(await ExpectAsync(Get, $"/api/services?categoryId={categoryId}&keyword=Bath", OK), serviceId) &&
            ContainsId(await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=DOG&weight=4&activeOnly=true", OK), firstOption) &&
            (await ExpectAsync(Get, $"/api/services/{serviceId}/options?species=CAT&weight=4&activeOnly=true", OK)).GetArrayLength() == 0,
            "Resource search and option filtering return only the requested catalog/species.");
        var extraCategory = Id(await ExpectAsync(Post, "/api/categories", Created, manager, new { name = "Temporary catalog" }));
        var extraService = Id(await ExpectAsync(Post, "/api/services", Created, manager,
            new { categoryId = extraCategory, serviceName = "Temporary service" }));
        var extraOptionBody = new { serviceId = extraService, species = "CAT", minWeight = 1, maxWeight = 8,
            unitPrice = 60_000, durationMinutes = 20 };
        var extraOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager, extraOptionBody));
        await ExpectAsync(Put, $"/api/service-options/{extraOption}", OK, manager, extraOptionBody with { durationMinutes = 25 });
        await ExpectAsync(Delete, $"/api/service-options/{extraOption}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/services/{extraService}", NoContent, manager);
        await ExpectAsync(Delete, $"/api/categories/{extraCategory}", NoContent, manager);
        Require((await ExpectAsync(Get, $"/api/categories/{extraCategory}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"/api/services/{extraService}", OK)).GetProperty("status").GetString() == "INACTIVE" &&
            (await ExpectAsync(Get, $"/api/service-options/{extraOption}", OK)).GetProperty("status").GetString() == "INACTIVE",
            "Catalog removal preserves all three records as INACTIVE.");
        Console.WriteLine("PASS RES-01 and RES-02: catalog management, search, and option selection.");
        Console.WriteLine("PASS Integration Resource: active catalog and historical descriptions on PostgreSQL.");
        Console.WriteLine("PASS API Resource: public reads, write permission and validation.");

        var start = DateTime.UtcNow.Date.AddDays(2).AddHours(9);
        var bookingBody = new { customerId, petId, bookingTime = start, serviceOptionIds = new[] { firstOption, secondOption } };
        await ExpectAsync(Post, bookings, Forbidden, customer, bookingBody);
        await ExpectAsync(Post, bookings, BadRequest, desk, bookingBody with { serviceOptionIds = [firstOption, firstOption] });
        // Giai đoạn 3: trường ngoài hợp đồng, giờ hẹn quá khứ và tùy chọn không khớp loài/cân nặng (BR-GEN-06, BR-RES-05).
        var unknownField = await SendAsync(Post, "/api/categories", manager, new { name = "Unknown field", colour = "red" });
        Require(unknownField.Status == BadRequest, $"Unknown JSON members should return 400, got {(int)unknownField.Status}.");
        var unknownProblem = JsonSerializer.Deserialize<JsonElement>(unknownField.Text);
        RequireProblem(unknownProblem, 400, "ValidationFailed", "Unknown JSON member");
        Require(unknownProblem.GetProperty("errors").TryGetProperty("colour", out _), "The 400 names the unknown member.");
        var pastBooking = await SendAsync(Post, bookings, desk, bookingBody with { bookingTime = DateTime.UtcNow.AddHours(-2) });
        Require(pastBooking.Status == BadRequest &&
            JsonSerializer.Deserialize<JsonElement>(pastBooking.Text).GetProperty("errors").TryGetProperty("bookingTime", out _),
            $"A booking in the past should be rejected on bookingTime, got {(int)pastBooking.Status}: {pastBooking.Text}");
        var catOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager,
            new { serviceId, unitPrice = 90_000, species = "CAT", durationMinutes = 30 }));
        var heavyDogOption = Id(await ExpectAsync(Post, "/api/service-options", Created, manager,
            new { serviceId, unitPrice = 200_000, species = "DOG", minWeight = 10, maxWeight = 40, durationMinutes = 60 }));
        foreach (var unfit in new[] { catOption, heavyDogOption })
        {
            var mismatch = await SendAsync(Post, bookings, desk, bookingBody with { serviceOptionIds = [firstOption, unfit] });
            Require(mismatch.Status == BadRequest && mismatch.Text.Contains(unfit.ToString()),
                $"Option {unfit} does not fit a 4 kg dog and should be rejected, got {(int)mismatch.Status}: {mismatch.Text}");
            await ExpectAsync(Delete, $"/api/service-options/{unfit}", NoContent, manager);
        }
        Console.WriteLine("PASS Validation: unknown members, past booking time and species/weight fit are rejected.");
        var booked = await ExpectAsync(Post, bookings, Created, desk, bookingBody);
        var bookingId = Id(booked);
        var bookingPath = $"{bookings}/{bookingId}";
        var statusPath = $"{bookings}/{bookingId}";
        await ExpectAsync(Post, invoices, Unauthorized, body: new { bookingId });
        await ExpectAsync(Post, invoices, Forbidden, staff, new { bookingId });
        await ExpectAsync(Post, invoices, Forbidden, customer, new { bookingId });
        await ExpectAsync(Post, invoices, BadRequest, desk, new { bookingId = 0 });
        await ExpectAsync(Post, invoices, NotFound, desk, new { bookingId = long.MaxValue });
        await ExpectAsync(Post, invoices, Conflict, desk, new { bookingId });
        Require(booked.GetProperty("status").GetString() == "PENDING", "New booking starts in PENDING.");
        var firstDetail = Id(Detail(booked, firstOption));
        var secondDetail = Id(Detail(booked, secondOption));
        await ExpectAsync(Put, $"/api/service-options/{firstOption}", OK, manager, Option(170_000, 30));
        Require(Detail(await ExpectAsync(Get, bookingPath, OK, customer), firstOption).GetProperty("unitPrice").GetDecimal() == originalPrice,
            "The booking preserves the price captured before the Resource price change.");
        await ExpectAsync(Patch, statusPath, BadRequest, desk, new { status = "confirmed", unknownField = true });
        await ExpectAsync(Patch, statusPath, OK, desk, new { status = "confirmed" });
        await ExpectAsync(Patch, statusPath, Conflict, desk, new { status = "completed" });
        Console.WriteLine("PASS API Booking: request shape, roles, price snapshot, and status transitions.");

        await DatabaseFixture.ExpectConstraintAsync(db, PostgresErrorCodes.UniqueViolation, "IX_accounts_login_phone", """
            INSERT INTO petspa_auth.accounts (login_phone, password_hash, customer_id)
            VALUES ($1, 'constraint-test', $2)
            """, customerPhone, otherId);
        await DatabaseFixture.ExpectConstraintAsync(db, PostgresErrorCodes.ForeignKeyViolation, "fk_booking_detail_booking", """
            INSERT INTO booking.booking_details (booking_id, service_options_id, unit_price)
            VALUES ($1, $2, 100000)
            """, long.MaxValue, firstOption);
        await DatabaseFixture.ExpectConstraintAsync(db, PostgresErrorCodes.CheckViolation, "ck_booking_details_unit_price", """
            UPDATE booking.booking_details SET unit_price = -1 WHERE id = $1
            """, firstDetail);
        Console.WriteLine("PASS Database: duplicate logins, orphan details, and negative prices fail PostgreSQL constraints.");

        await using (var scope = app.Services.CreateAsyncScope())
        await using (var transaction = await db.BeginTransactionAsync())
        {
            var provider = scope.ServiceProvider.GetRequiredService<IBookingModule>();
            var candidate = await provider.GetHandoffCandidateAsync(bookingId, transaction);
            Require(candidate is { Status: BookingContractStatus.Success, Value: { } value } &&
                value.Details.Select(detail => detail.BookingDetailId).ToHashSet().SetEquals([firstDetail, secondDetail]),
                "Booking exposes the persisted details in the caller's transaction.");
            var marked = await provider.MarkSessionsCreatedAsync(bookingId, [firstDetail, secondDetail], transaction);
            Require(marked.Status == BookingContractStatus.Success, "The real Booking contract saves the handoff marker.");
            await transaction.RollbackAsync();
        }
        Require(await SqlAsync("SELECT sessions_created_at IS NULL FROM booking.booking WHERE id = $1", bookingId) is true,
            "Rolling back the caller's transaction also rolls back the Booking handoff marker.");
        Console.WriteLine("PASS Integration Booking: handoff participates in the caller's PostgreSQL transaction.");

        var rooms = await ExpectAsync(Post, "/api/rooms", OK, manager, new { roomName = "Bath room", roomType = "BATH" });
        var roomId = Id(rooms.EnumerateArray().Single());
        var reserveRooms = await ExpectAsync(Post, "/api/rooms", OK, manager, new { roomName = "Reserve room", roomType = "BATH" });
        var reserveRoomId = Id(reserveRooms.EnumerateArray().Single(room => Id(room) != roomId));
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
        // Route số ít cũ vẫn chạy trong thời gian chuyển đổi và báo route thay thế qua header.
        using (var legacyRooms = new HttpRequestMessage(Get, "/api/room"))
        {
            legacyRooms.Headers.Authorization = new AuthenticationHeaderValue("Bearer", desk);
            using var legacyResponse = await client.SendAsync(legacyRooms);
            Require(legacyResponse.StatusCode == OK && legacyResponse.Headers.TryGetValues("Deprecation", out var deprecation) &&
                deprecation.Single() == "true" && legacyResponse.Headers.TryGetValues("Link", out var link) &&
                link.Single().Contains("/api/rooms"), "The legacy /api/room alias still answers and points to /api/rooms.");
        }
        // Ma trận quyền: ghi phòng chỉ quản lý (OPS-01); admin quản trị nhân sự nhưng không làm nghiệp vụ quầy (D-06).
        await ExpectAsync(Post, "/api/rooms", Forbidden, desk, new { roomName = "Desk room", roomType = "BATH" });
        await ExpectAsync(Put, $"/api/rooms/{reserveRoomId}", Forbidden, desk, new { status = "MAINTENANCE" });
        foreach (var (path, token) in new[]
        {
            ("/api/rooms", customer), ("/api/rooms", admin), (bookings, admin), (invoices, admin),
            ("/api/service-sessions/current", admin), ("/api/service-sessions/current", customer),
            ("/api/staff/available", staff), ("/api/staff-shifts", desk), ("/api/me/notifications", customer)
        })
            await ExpectAsync(Get, path, Forbidden, token);
        await ExpectAsync(Get, "/api/staff", OK, admin);
        await ExpectAsync(Get, "/api/staff-shifts", OK, admin);
        Console.WriteLine("PASS API authorization: room writes, admin scope and staff-only routes follow the role matrix.");
        await ExpectAsync(Put, $"/api/rooms/{reserveRoomId}", OK, manager, new { status = "MAINTENANCE" });
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/unavailable", OK, desk), reserveRoomId),
            "Maintenance makes the reserve room unavailable now.");
        await ExpectAsync(Put, $"/api/rooms/{reserveRoomId}", OK, manager, new { roomName = "Backup room", status = "AVAILABLE" });
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/available", OK, desk), reserveRoomId),
            "The room is available again after maintenance.");
        var reserveStaff = await ExpectAsync(Post, "/api/staff", Created, manager, new
        {
            fullName = "Reserve groomer", gender = "OTHER", email = "reserve@example.test", phone = "0900000016",
            position = "Groomer", role = "STAFF", status = "ACTIVE"
        });
        var reserveStaffId = Id(reserveStaff);
        Require(ContainsId(await ExpectAsync(Get, "/api/staff", OK, manager), reserveStaffId) &&
            Id(await ExpectAsync(Get, $"/api/staff/{reserveStaffId}", OK, manager)) == reserveStaffId,
            "The manager can list and open the new staff profile.");
        await ExpectAsync(Put, $"/api/staff/{reserveStaffId}", OK, manager, new { position = "Senior groomer" });
        var shiftDate = DateOnly.FromDateTime(start);
        var shiftStart = new TimeOnly(9, 0);
        var shiftEnd = new TimeOnly(12, 0);
        var shiftRequest = new { staffId, shiftDate, startTime = shiftStart, endTime = shiftEnd };
        var shiftSubmissions = await SubmitConcurrentlyAsync("LOCK TABLE operation.staff_shift IN SHARE MODE", [],
            () => SendAsync(Post, "/api/staff-shifts", manager, shiftRequest));
        Require(shiftSubmissions.Select(result => result.Status).Order().SequenceEqual([Created, Conflict]),
            "Concurrent overlapping shifts must return one 201 and one 409.");
        Require(await SqlAsync("SELECT count(*) FROM operation.staff_shift WHERE staff_id = $1 AND shift_date = $2", staffId, shiftDate) is 1L,
            "Concurrent shift requests committed exactly one shift.");
        var shift = JsonSerializer.Deserialize<JsonElement>(shiftSubmissions.Single(result => result.Status == Created).Text);
        Require(shift.GetProperty("staffId").GetInt64() == staffId && shift.GetProperty("status").GetString() == "SCHEDULED",
            "The shift endpoint returns the assigned staff and initial status.");
        var reserveShift = await ExpectAsync(Post, "/api/staff-shifts", Created, manager,
            shiftRequest with { staffId = reserveStaffId, shiftDate = DateOnly.FromDateTime(DateTime.UtcNow) });
        var staffShiftPath = "/api/staff-shifts";
        var spareShift = await ExpectAsync(Post, staffShiftPath, Created, manager,
            shiftRequest with { shiftDate = shiftDate.AddDays(1) });
        var sparePath = $"{staffShiftPath}/{Id(spareShift)}";
        await ExpectAsync(Put, sparePath, OK, manager, new { shiftDate = shiftDate.AddDays(2), startTime = shiftStart, endTime = shiftEnd });
        await ExpectAsync(Delete, sparePath, NoContent, manager);
        var cancelledShifts = await ExpectAsync(Get,
            $"{staffShiftPath}?date={shiftDate.AddDays(2):yyyy-MM-dd}&staffId={staffId}&status=CANCELLED", OK, manager);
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
        await ExpectAsync(Get, staffShiftPath + "?pageSize=1", Forbidden, desk);
        var shiftsPage = await ExpectAsync(Get, staffShiftPath + "?pageSize=1", OK, manager);
        var shiftsCursor = Uri.EscapeDataString(shiftsPage.GetProperty("nextCursor").GetString()!);
        var nextShiftsPage = await ExpectAsync(Get, staffShiftPath + "?pageSize=1&cursor=" + shiftsCursor, OK, manager);
        Require(Id(shiftsPage.GetProperty("items")[0]) != Id(nextShiftsPage.GetProperty("items")[0]),
            "Shift listing resumes after the first page.");
        var reserveShiftPath = $"{staffShiftPath}/{Id(reserveShift)}";
        await ExpectAsync(Post, reserveShiftPath + "/start", Forbidden, staff);
        Require((await ExpectAsync(Post, reserveShiftPath + "/start", OK, manager)).GetProperty("status").GetString() == "WORKING" &&
            ContainsId(await ExpectAsync(Get, "/api/staff/available", OK, desk), reserveStaffId),
            "Starting a shift makes its unassigned employee available now.");
        Require((await ExpectAsync(Post, reserveShiftPath + "/finish", OK, manager)).GetProperty("status").GetString() == "COMPLETED",
            "Finishing a working shift records completion.");
        await ExpectAsync(Post, staffShiftPath, Created, manager,
            shiftRequest with { staffId = reserveStaffId, startTime = shiftEnd, endTime = shiftEnd.AddHours(2) });
        var shifts = integrations.GetRequiredService<IStaffShiftRepository>();
        Require(await shifts.HasOverlappingShiftAsync(staffId, shiftDate, shiftStart, shiftStart.AddHours(1), null, default) &&
            !await shifts.HasOverlappingShiftAsync(staffId, shiftDate, shiftEnd, shiftEnd.AddHours(1), null, default),
            "The Operation repository finds a persisted overlap and accepts an adjacent interval.");
        Console.WriteLine("PASS Integration Operation: PostgreSQL shift overlap and adjacent intervals.");
        var firstSlot = new { bookingDetailId = firstDetail, roomId, expectedStartAt = start, expectedFinishAt = start.AddHours(1) };
        var secondSlot = new { bookingDetailId = secondDetail, roomId, expectedStartAt = start.AddHours(1), expectedFinishAt = start.AddHours(2) };
        await ExpectAsync(Post, sessions, Conflict, manager, new
        {
            bookingId, items = new[] { firstSlot, secondSlot with { expectedStartAt = start.AddMinutes(30) } }
        });
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE booking_id = $1", bookingId) is 0L &&
            await SqlAsync("SELECT sessions_created_at IS NULL FROM booking.booking WHERE id = $1", bookingId) is true,
            "Rejected handoff leaves no sessions or booking handoff marker in PostgreSQL.");

        var handoff = new { bookingId, items = new[] { firstSlot, secondSlot } };
        var submissions = await SubmitConcurrentlyAsync("SELECT id FROM booking.booking WHERE id = $1 FOR UPDATE", [bookingId],
            () => SendAsync(Post, sessions, manager, handoff));
        Require(submissions.Select(result => result.Status).Order().SequenceEqual([OK, Created]),
            $"Concurrent handoff should create and return one group, got {submissions[0].Status}/{submissions[1].Status}.");
        var createdSessions = JsonSerializer.Deserialize<JsonElement>(submissions[0].Text).GetProperty("sessions");
        var replayedSessions = JsonSerializer.Deserialize<JsonElement>(submissions[1].Text).GetProperty("sessions");
        Require(createdSessions.GetArrayLength() == 2 && createdSessions.EnumerateArray().Select(Id).Order()
            .SequenceEqual(replayedSessions.EnumerateArray().Select(Id).Order()), "Handoff replay returns the original two session IDs.");
        Require(await SqlAsync("SELECT count(*) FROM operation.service_session WHERE booking_id = $1", bookingId) is 2L,
            "Concurrent requests committed exactly one group of two sessions.");
        Console.WriteLine("PASS Concurrency: registration, overlapping shifts, and overlapping handoff commit once.");
        var firstSession = $"{sessions}/{Id(createdSessions.EnumerateArray().Single(s => s.GetProperty("bookingDetailId").GetInt64() == firstDetail))}";
        var secondSession = $"{sessions}/{Id(createdSessions.EnumerateArray().Single(s => s.GetProperty("bookingDetailId").GetInt64() == secondDetail))}";
        await ExpectAsync(Put, bookingPath + "/services", Conflict, desk, new { serviceOptionIds = new[] { firstOption } });
        await ExpectAsync(Delete, bookingPath, Conflict, desk);
        await ExpectAsync(Post, firstSession + "/start", Forbidden, staff);
        var firstAssignment = await ExpectAsync(Post, firstSession + "/assignments", Created, manager, new { staffId });
        var assignmentId = Id(firstAssignment);
        Require(Id(await ExpectAsync(Post, firstSession + "/assignments", OK, manager, new { staffId })) == assignmentId &&
            firstAssignment.GetProperty("notificationId").GetInt64() > 0, "Assignment retry keeps the original assignment and notification.");
        var secondStart = start.AddHours(3);
        var secondEnd = secondStart.AddHours(1);
        Require((await ExpectAsync(Put, secondSession, OK, desk,
            new { roomId = reserveRoomId, expectedStartAt = secondStart, expectedFinishAt = secondEnd }))
            .GetProperty("roomId").GetInt64() == reserveRoomId, "A waiting session can move to another room and time.");
        await ExpectAsync(Post, staffShiftPath, Created, manager,
            shiftRequest with { startTime = shiftEnd, endTime = shiftEnd.AddHours(2) });
        var secondAssignment = Id(await ExpectAsync(Post, secondSession + "/assignments", Created, manager, new { staffId }));
        var reassigned = await ExpectAsync(Put, $"{secondSession}/assignments/{secondAssignment}", OK, desk, new { staffId = reserveStaffId });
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
        Require(Id(await ExpectAsync(Post, reminderPath, OK, desk, new { assignmentId }, "reminder-for-e2e")) == Id(reminder),
            "A repeated reminder key returns the same notification.");
        Require((await ExpectAsync(Get, "/api/me/service-sessions", OK, staff)).EnumerateArray()
            .Any(session => firstSession == $"{sessions}/{session.GetProperty("serviceSessionId").GetInt64()}"),
            "The assigned staff sees the session.");
        var notifications = await ExpectAsync(Get, "/api/me/notifications", OK, staff);
        Require(notifications.GetProperty("items").EnumerateArray().Any(item =>
            item.GetProperty("type").GetString() == "ASSIGNED" && item.GetProperty("staffAssignmentId").GetInt64() == assignmentId) &&
            ContainsId(notifications.GetProperty("items"), Id(reminder)), "The assigned staff sees the assignment and reminder.");
        await ExpectAsync(Get, firstSession, OK, staff);
        // Polling có điều kiện: cùng ETag thì 304 không body; thông báo đổi thì 200 với ETag mới.
        var (firstPoll, pollTag, _) = await ConditionalGetAsync("/api/me/notifications", staff, null);
        var (unchangedPoll, _, unchangedBody) = await ConditionalGetAsync("/api/me/notifications", staff, pollTag);
        Require(firstPoll == OK && pollTag is not null && unchangedPoll == NotModified && unchangedBody.Length == 0,
            $"Unchanged notifications should return 304 for the same ETag, got {firstPoll}/{unchangedPoll}.");
        await ExpectAsync(Put, $"/api/me/notifications/{Id(reminder)}/read", Forbidden, desk);
        await ExpectAsync(Put, $"/api/me/notifications/{Id(reminder)}/read", NoContent, staff);
        Require((await ExpectAsync(Get, "/api/me/notifications", OK, staff)).GetProperty("items")
            .EnumerateArray().Single(item => Id(item) == Id(reminder)).GetProperty("isRead").GetBoolean(),
            "The intended recipient can mark the reminder as read.");
        var (changedPoll, changedTag, _) = await ConditionalGetAsync("/api/me/notifications", staff, pollTag);
        Require(changedPoll == OK && changedTag is not null && changedTag != pollTag,
            "Marking a notification as read changes the ETag so the next poll returns the new list.");
        Console.WriteLine("PASS API polling: ETag returns 304 while notifications are unchanged.");
        var firstRange = Range(start, start.AddHours(1));
        Require(ContainsId(await ExpectAsync(Get, "/api/rooms/unavailable" + firstRange, OK, manager), roomId) &&
            ContainsId(await ExpectAsync(Get, "/api/staff/unavailable" + firstRange, OK, manager), staffId) &&
            ContainsId(await ExpectAsync(Get, "/api/staff/available" + Range(start.AddHours(1), start.AddHours(2)), OK, manager), staffId),
            "Room and staff availability reflects real assignments, including adjacent intervals.");
        await ExpectAsync(Get, $"/api/rooms/available?startTime={start:O}", BadRequest, manager);
        Console.WriteLine("PASS API Operation: shifts, handoff, permissions, and availability validation.");

        // Tạo tình trạng Booking từ chối cập nhật để kiểm tra rollback của Operation.
        await SqlAsync("UPDATE booking.booking SET status = 'PENDING' WHERE id = $1", bookingId);
        await ExpectAsync(Post, firstSession + "/start", Conflict, staff);
        var waiting = await ExpectAsync(Get, firstSession, OK, manager);
        Require(waiting.GetProperty("status").GetString() == "WAITING" && waiting.GetProperty("startedAt").ValueKind == JsonValueKind.Null,
            "Booking rejection rolls back the Operation state and start time.");
        await SqlAsync("UPDATE booking.booking SET status = 'CONFIRMED' WHERE id = $1", bookingId);
        await ExpectAsync(Post, firstSession + "/start", OK, staff);
        Require(ContainsId(await ExpectAsync(Get, "/api/staff/unavailable", OK, desk), staffId),
            "The assigned employee performing a session is busy now.");
        await ExpectAsync(Post, firstSession + "/complete", OK, staff);
        await ExpectAsync(Delete, secondSession, NoContent, manager);
        var currentPath = sessions + "/current";
        var readyToComplete = await ExpectAsync(Get, currentPath, OK, desk);
        Require(readyToComplete.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCompleteBooking").GetBoolean()),
            "Operation exposes the finished service group before Booking is completed.");
        var completed = await ExpectAsync(Patch, statusPath, OK, desk, new { status = "completed" });
        Require(completed.GetProperty("status").GetString() == "COMPLETED" &&
            Detail(completed, firstOption).GetProperty("status").GetString() == "COMPLETED" &&
            Detail(completed, secondOption).GetProperty("status").GetString() == "CANCELLED",
            "Completing and cancelling the Operation sessions updates both Booking details.");
        Console.WriteLine("PASS Operation and Booking: handoff, availability, rollback, and completion.");
        Console.WriteLine("PASS OPS-01 to OPS-18 and OPS-20 to OPS-22: rooms, staff, shifts, sessions, assignments and notifications.");

        var beforeInvoice = await ExpectAsync(Get, currentPath, OK, manager);
        Require(beforeInvoice.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCreateInvoice").GetBoolean()),
            "Completed work is listed as ready for invoicing.");
        await ExpectAsync(Patch, statusPath, BadRequest, desk, new { status = "paid" });
        var invoiceSubmissions = await SubmitConcurrentlyAsync("LOCK TABLE billing.invoice IN SHARE MODE", [],
            () => SendAsync(Post, invoices, desk, new { bookingId }));
        Require(invoiceSubmissions.Select(result => result.Status).Order().SequenceEqual([OK, Created]),
            "Concurrent creation returns one 201 and one 200.");
        var firstInvoice = JsonSerializer.Deserialize<JsonElement>(invoiceSubmissions.Single(result => result.Status == Created).Text);
        var firstInvoiceId = Id(firstInvoice);
        Require(Id(JsonSerializer.Deserialize<JsonElement>(invoiceSubmissions.Single(result => result.Status == OK).Text)) == firstInvoiceId
            && await SqlAsync("SELECT count(*) FROM billing.invoice WHERE booking_id = $1", bookingId) is 1L,
            "Concurrent creation commits a single invoice and replays its ID.");
        var line = firstInvoice.GetProperty("items").EnumerateArray().Single();
        Require(firstInvoice.GetProperty("status").GetString() == "UNPAID" && firstInvoice.GetProperty("paidAt").ValueKind == JsonValueKind.Null &&
            firstInvoice.GetProperty("subtotal").GetDecimal() == originalPrice && firstInvoice.GetProperty("discountAmount").GetDecimal() == 0 &&
            firstInvoice.GetProperty("totalAmount").GetDecimal() == originalPrice && firstInvoice.GetProperty("payments").GetArrayLength() == 0 &&
            line.GetProperty("bookingDetailId").GetInt64() == firstDetail && line.GetProperty("quantity").GetInt32() == 1 &&
            line.GetProperty("unitPrice").GetDecimal() == originalPrice && line.GetProperty("amount").GetDecimal() == originalPrice &&
            line.GetProperty("description").GetString() == "Bath", "Only the completed service is billed at the saved decimal price.");
        var firstInvoicePath = $"{invoices}/{firstInvoiceId}";
        await ExpectAsync(Put, $"/api/services/{serviceId}", OK, manager,
            new { categoryId, serviceName = "Bath renamed", description = "Updated catalog copy" });
        Require((await ExpectAsync(Get, firstInvoicePath, OK, desk)).GetProperty("items")[0].GetProperty("description").GetString() == "Bath",
            "Updating Resource does not change the stored invoice snapshot.");
        var afterInvoice = await ExpectAsync(Get, currentPath, OK, manager);
        Require(!afterInvoice.GetProperty("items").EnumerateArray().Any(group => group.GetProperty("bookingId").GetInt64() == bookingId),
            "An active invoice removes the booking from Operation's current work.");
        var billing = integrations.GetRequiredService<IBillingModule>();
        Require((await billing.GetBookingIdsWithActiveInvoicesAsync([bookingId, long.MaxValue], default)).SequenceEqual([bookingId]),
            "Billing returns the requested booking with an active invoice and ignores missing invoices.");
        await SqlAsync("UPDATE billing.invoice SET status = 'CANCELLED' WHERE id = $1", firstInvoiceId);
        Require((await billing.GetBookingIdsWithActiveInvoicesAsync([bookingId], default)).Count == 0,
            "Billing excludes a cancelled invoice from the PostgreSQL query.");
        var afterCancellation = await ExpectAsync(Get, currentPath, OK, manager);
        Require(afterCancellation.GetProperty("items").EnumerateArray().Any(group =>
            group.GetProperty("bookingId").GetInt64() == bookingId && group.GetProperty("canCreateInvoice").GetBoolean()),
            "The HTTP work queue allows invoicing again when the previous invoice is cancelled.");
        await ExpectAsync(Put, firstInvoicePath + "/discount", Conflict, manager, new { discountAmount = 0 });
        await ExpectAsync(Post, firstInvoicePath + "/payments", Conflict, desk,
            new { amount = originalPrice, paymentMethod = "CASH" }, "cancelled-invoice");
        var replacement = await ExpectAsync(Post, invoices, Created, manager, new { bookingId });
        var invoiceId = Id(replacement);
        Require(invoiceId != firstInvoiceId && replacement.GetProperty("items")[0].GetProperty("description").GetString() == "Bath renamed" &&
            replacement.GetProperty("totalAmount").GetDecimal() == originalPrice, "A replacement invoice snapshots the latest description and original price.");
        var invoicePath = $"{invoices}/{invoiceId}";
        Console.WriteLine("PASS BILL-01: eligibility, snapshot, concurrent creation, retry, and Operation queue.");

        var discountPath = invoicePath + "/discount";
        await ExpectAsync(Put, discountPath, Forbidden, desk, new { discountAmount = 0 });
        await ExpectAsync(Put, discountPath, Forbidden, admin, new { discountAmount = 0 });
        await ExpectAsync(Put, $"{invoices}/{long.MaxValue}/discount", NotFound, manager, new { discountAmount = 0 });
        foreach (var invalidDiscount in new[] { -1m, originalPrice + 0.01m, 0.001m })
            await ExpectAsync(Put, discountPath, UnprocessableEntity, manager, new { discountAmount = invalidDiscount });
        await ExpectAsync(Put, discountPath, UnprocessableEntity, manager, new { });
        Require((await ExpectAsync(Get, invoicePath, OK, desk)).GetProperty("totalAmount").GetDecimal() == originalPrice,
            "Rejected discounts leave the invoice total unchanged.");
        Require((await ExpectAsync(Put, discountPath, OK, manager, new { discountAmount = originalPrice }))
            .GetProperty("totalAmount").GetDecimal() == 0, "A full discount is valid.");
        var paymentPath = invoicePath + "/payments";
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk, new { amount = 0, paymentMethod = "CASH" }, "zero-amount");
        const decimal discountAmount = 10_000.05m;
        const decimal amountDue = originalPrice - discountAmount;
        var discountRequest = new { discountAmount };
        var discounted = await ExpectAsync(Put, discountPath, OK, manager, discountRequest);
        Require(discounted.GetProperty("subtotal").GetDecimal() == originalPrice &&
            discounted.GetProperty("discountAmount").GetDecimal() == discountAmount &&
            discounted.GetProperty("totalAmount").GetDecimal() == amountDue &&
            discounted.GetRawText() == (await ExpectAsync(Put, discountPath, OK, manager, discountRequest)).GetRawText(),
            "Discount replaces the previous value and replay returns the same totals and timestamp.");
        Console.WriteLine("PASS BILL-02: manager permission, amount bounds, decimal arithmetic, UNPAID and idempotent discount.");

        var cashRequest = new { amount = amountDue, paymentMethod = "CASH" };
        const string cashKey = "billing-e2e-cash";
        await ExpectAsync(Post, paymentPath, Forbidden, staff, cashRequest, cashKey);
        await ExpectAsync(Post, paymentPath, BadRequest, desk, cashRequest);
        await ExpectAsync(Post, paymentPath, BadRequest, desk, cashRequest, "too,many");
        await ExpectAsync(Post, $"{invoices}/{long.MaxValue}/payments", NotFound, desk, cashRequest, cashKey);
        await ExpectAsync(Post, paymentPath, UnprocessableEntity, desk, cashRequest with { amount = amountDue - 0.01m }, cashKey);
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
        Require(receipt.GetProperty("bookingStatus").GetString() == "PAID" &&
            receipt.GetProperty("invoice").GetProperty("status").GetString() == "PAID" &&
            receipt.GetProperty("invoice").GetProperty("paidAt").GetDateTime() == payment.GetProperty("paidAt").GetDateTime() &&
            payment.GetProperty("status").GetString() == "SUCCESS" && payment.GetProperty("amount").GetDecimal() == amountDue &&
            payment.GetProperty("transactionReference").ValueKind == JsonValueKind.Null &&
            await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", invoiceId) is 1L &&
            (await ExpectAsync(Get, bookingPath, OK, desk)).GetProperty("status").GetString() == "PAID",
            "The receipt and persisted Booking, Invoice and Payment agree after commit.");
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest with { amount = amountDue + 1m }, cashKey);
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest with { paymentMethod = "BANK_TRANSFER" }, cashKey);
        await ExpectAsync(Post, paymentPath, Conflict, desk, cashRequest, "a-different-cash-key");
        await ExpectAsync(Put, discountPath, Conflict, manager, new { discountAmount = 0 });
        Require(Id(await ExpectAsync(Post, invoices, OK, desk, new { bookingId })) == invoiceId,
            "Creation replays the active invoice after the booking is PAID.");

        var bankBooking = await BillableFixtureAsync();
        var bankInvoice = await ExpectAsync(Post, invoices, Created, desk, new { bookingId = bankBooking });
        var bankInvoiceId = Id(bankInvoice);
        var bankPath = $"{invoices}/{bankInvoiceId}/payments";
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
        await ExpectAsync(Post, invoices, Conflict, desk, new { bookingId = otherBooking });
        await SqlAsync("UPDATE booking.booking_details SET service_options_id = $1 WHERE booking_id = $2", firstOption, otherBooking);
        var otherInvoiceId = Id(await ExpectAsync(Post, invoices, Created, desk, new { bookingId = otherBooking }));
        await ExpectAsync(Post, $"{invoices}/{otherInvoiceId}/payments", Conflict, desk, bankRequest, "bank-key-3");
        await AssertUnrecordedAsync(otherInvoiceId);
        Require(await SqlAsync("SELECT status FROM booking.booking WHERE id = $1", otherBooking) is "COMPLETED",
            "A duplicate bank reference cannot settle another invoice or its booking.");
        Console.WriteLine("PASS BILL-03: cash, bank transfer, validation, atomic rollback, 503 retry, and conflicting keys/references.");

        await ExpectAsync(Get, invoices, Unauthorized);
        await ExpectAsync(Get, invoicePath, Forbidden, customer);
        await ExpectAsync(Get, $"{invoices}/{long.MaxValue}", NotFound, manager);
        await ExpectAsync(Get, invoices + "?status=3", BadRequest, desk);
        await ExpectAsync(Get, invoices + "?pageSize=0", BadRequest, desk);
        await ExpectAsync(Get, invoices + "?from=2026-10-02T00:00:00Z&to=2026-10-01T00:00:00Z", BadRequest, desk);
        var paged = await ExpectAsync(Get, $"{invoices}?bookingId={bookingId}&pageSize=1", OK, desk);
        Require(Id(paged.GetProperty("items").EnumerateArray().Single()) == invoiceId &&
            paged.GetProperty("nextCursor").GetInt64() == invoiceId, "The first page has the newest invoice and a cursor.");
        var lastPage = await ExpectAsync(Get, $"{invoices}?bookingId={bookingId}&pageSize=1&cursor={invoiceId}", OK, desk);
        Require(Id(lastPage.GetProperty("items").EnumerateArray().Single()) == firstInvoiceId &&
            lastPage.GetProperty("nextCursor").ValueKind == JsonValueKind.Null, "The next page has the cancelled invoice exactly once.");
        var createdAt = replacement.GetProperty("createdAt").GetDateTime();
        var dateFilter = $"from={createdAt:O}&to={createdAt.AddSeconds(1):O}";
        var matches = await ExpectAsync(Get, $"{invoices}?bookingId={bookingId}&status=paid&{dateFilter}", OK, manager);
        Require(Id(matches.GetProperty("items").EnumerateArray().Single()) == invoiceId, "Booking, status and time filters compose.");
        var empty = await ExpectAsync(Get, $"{invoices}?bookingId={bookingId}&status=paid&to={createdAt:O}", OK, desk);
        Require(empty.GetProperty("items").GetArrayLength() == 0, "The upper time boundary is exclusive.");
        var invoiceDetail = await ExpectAsync(Get, invoicePath, OK, desk);
        Require(invoiceDetail.GetProperty("discountAmount").GetDecimal() == discountAmount &&
            Id(invoiceDetail.GetProperty("payments").EnumerateArray().Single()) == Id(payment) &&
            invoiceDetail.GetProperty("items")[0].GetProperty("unitPrice").GetDecimal() == originalPrice,
            "Invoice detail includes the persisted discount, item snapshot and receipt.");
        Console.WriteLine("PASS BILL-04: authorization, lookup, filters, cursor pagination, empty page, and printable detail.");
        Console.WriteLine("PASS E2E-01: create, confirm, assign, notify, complete, invoice and settle through HTTP.");

        var editedBooking = Id(await ExpectAsync(Post, bookings, Created, desk, bookingBody));
        var editedPath = $"{bookings}/{editedBooking}";
        var retainedDetail = Id(Detail(await ExpectAsync(Get, editedPath, OK, desk), firstOption));
        var editedServices = await ExpectAsync(Put, editedPath + "/services", OK, desk, new { serviceOptionIds = new[] { firstOption } });
        Require(editedServices.GetProperty("services").GetArrayLength() == 1 && Id(Detail(editedServices, firstOption)) == retainedDetail,
            "Service replacement preserves the selected booking detail.");
        var rescheduled = start.AddDays(2);
        const string alternateContact = "0900000015";
        var edited = await ExpectAsync(Put, editedPath, OK, desk, new
        {
            bookingTime = rescheduled, contactName = "Alternate contact", contactPhone = alternateContact, note = "Rescheduled"
        });
        Require(edited.GetProperty("bookingTime").GetDateTime() == rescheduled &&
            edited.GetProperty("contactPhone").GetString() == alternateContact && edited.GetProperty("note").GetString() == "Rescheduled",
            "The receptionist can reschedule and update contact details before check-in.");
        var bookingSearch = await ExpectAsync(Get,
            $"{bookings}?date={rescheduled:yyyy-MM-dd}&status=PENDING&customerId={customerId}&contactPhone={alternateContact}", OK, desk);
        Require(Id(bookingSearch.GetProperty("items").EnumerateArray().Single()) == editedBooking,
            "Booking search combines date, status, customer and saved contact phone.");
        var bookingPage = await ExpectAsync(Get, bookings + "?pageSize=1", OK, desk);
        var bookingCursor = Uri.EscapeDataString(bookingPage.GetProperty("nextCursor").GetString()!);
        var nextBookingPage = await ExpectAsync(Get, bookings + "?pageSize=1&cursor=" + bookingCursor, OK, desk);
        Require(Id(bookingPage.GetProperty("items")[0]) != Id(nextBookingPage.GetProperty("items")[0]),
            "The next booking page resumes after the first without duplicating the previous entry.");
        await ExpectAsync(Patch, $"/api/booking/{editedBooking}", OK, desk, new { status = "confirmed" });
        var cancellationGroup = await ExpectAsync(Post, sessions, Created, desk, new
        {
            bookingId = editedBooking, items = new[] { new { bookingDetailId = retainedDetail, roomId,
                expectedStartAt = rescheduled, expectedFinishAt = rescheduled.AddHours(1) } }
        });
        await ExpectAsync(Delete, editedPath, Conflict, desk);
        await ExpectAsync(Delete, $"{sessions}/{Id(cancellationGroup.GetProperty("sessions").EnumerateArray().Single())}", NoContent, desk);
        await ExpectAsync(Patch, $"{bookings}/{editedBooking}", Conflict, desk, new { status = "completed" });
        await ExpectAsync(Delete, editedPath, NoContent, desk);
        await ExpectAsync(Delete, editedPath, NoContent, desk);
        Require((await ExpectAsync(Get, editedPath, OK, desk)).GetProperty("status").GetString() == "CANCELLED",
            "After the whole session group is cancelled, Booking can cancel and retain the history.");
        await ExpectAsync(Post, invoices, Conflict, desk, new { bookingId = editedBooking });
        Console.WriteLine("PASS BOOK-01 to BOOK-07: creation, service and metadata edits, cancellation, search, status and pagination.");

        var otherPet = Id(await ExpectAsync(Post, $"{customers}/{otherId}/pets", Created, desk,
            new { customerId = otherId, name = "Spare pet", species = "DOG", weight = 4, height = 25 }));
        var otherBookingBody = bookingBody with { customerId = otherId, petId = otherPet, serviceOptionIds = [firstOption] };
        var retainedBooking = Id(await ExpectAsync(Post, bookings, Created, desk, otherBookingBody));
        Require((await ExpectAsync(Put, $"/api/pets/{otherPet}", OK, desk, new { status = "INACTIVE" }))
            .GetProperty("status").GetString() == "INACTIVE", "The receptionist can deactivate the pet.");
        await ExpectAsync(Post, bookings, BadRequest, desk, otherBookingBody);
        Require((await ExpectAsync(Put, $"{customers}/{otherId}", OK, manager, new { status = "INACTIVE" }))
            .GetProperty("status").GetString() == "INACTIVE" &&
            Id(await ExpectAsync(Get, $"{bookings}/{retainedBooking}", OK, desk)) == retainedBooking,
            "Deactivating the customer preserves the existing booking history.");
        await ExpectAsync(Delete, $"{bookings}/{retainedBooking}", NoContent, desk);
        Console.WriteLine("PASS CUS-05: deactivation denies new booking and retains the previous booking.");

        var (secondDevice, _) = await LoginAsync(customerPhone, "customer");
        Require(secondDevice != customer, "The two logins issue distinct sessions.");
        await ExpectAsync(Get, bookingPath, OK, secondDevice);
        await ExpectAsync(Post, "/api/auth/logout", NoContent, customer);
        await ExpectAsync(Get, bookingPath, Unauthorized, customer);
        await ExpectAsync(Get, bookingPath, Unauthorized, secondDevice);
        var (freshToken, _) = await LoginAsync(customerPhone, "customer");
        await ExpectAsync(Get, bookingPath, OK, freshToken);
        Console.WriteLine("PASS Auth: logout revokes both sessions and fresh login restores access.");

        // Khóa tạm: đủ 5 lần sai liên tiếp thì mật khẩu đúng cũng bị từ chối, nhưng phiên đang dùng vẫn hợp lệ.
        for (var attempt = 0; attempt < 5; attempt++)
            await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = customerPhone, password = "Wrong-password-123" });
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = customerPhone, password });
        await ExpectAsync(Get, bookingPath, OK, freshToken);
        Require(await SqlAsync(
                "SELECT locked_until_utc > now() AND failed_login_count = 0 FROM petspa_auth.accounts WHERE customer_id = $1",
                customerId) is true,
            "Five consecutive failures lock new logins and reset the counter.");
        Console.WriteLine("PASS Auth: repeated wrong passwords lock new logins without ending the active session.");
        await app.StopAsync();

        Task<object?> SqlAsync(string sql, params object[] values) => DatabaseFixture.ScalarAsync(db, sql, values);

        async Task AssertUnrecordedAsync(long id)
        {
            Require(await SqlAsync("SELECT status = 'UNPAID' AND paid_at IS NULL FROM billing.invoice WHERE id = $1", id) is true &&
                await SqlAsync("SELECT count(*) FROM billing.payment WHERE invoice_id = $1", id) is 0L,
                "Failed payment rolled back both Invoice and Payment.");
        }

        async Task<long> BillableFixtureAsync()
        {
            var id = Id(await ExpectAsync(Post, bookings, Created, desk, bookingBody with { serviceOptionIds = [firstOption] }));
            await SqlAsync("UPDATE booking.booking_details SET status = 'COMPLETED' WHERE booking_id = $1", id);
            await SqlAsync("""
                UPDATE booking.booking SET status = 'COMPLETED', sessions_created_at = now(),
                handed_off_detail_ids = ARRAY(SELECT id FROM booking.booking_details WHERE booking_id = $1)
                WHERE id = $1
                """, id);
            return id;
        }

        async Task TestDatabaseOutageAsync(string token)
        {
            using var unavailablePort = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            unavailablePort.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            var unavailableConnection = new NpgsqlConnectionStringBuilder
            {
                Host = IPAddress.Loopback.ToString(), Port = ((IPEndPoint)unavailablePort.LocalEndPoint!).Port,
                Database = "petspa_unavailable", Username = "petspa_test", Timeout = 2, SslMode = SslMode.Disable
            };
            await using var unavailableApp = PetSpaApplication.Build(CreateServerBuilder(unavailableConnection.ConnectionString));
            using var unavailableClient = await StartClientAsync(unavailableApp);
            using var live = await unavailableClient.GetAsync("/health");
            using var ready = await unavailableClient.GetAsync("/health/ready");
            using var login = await unavailableClient.PostAsJsonAsync("/api/auth/login", new { phone = managerPhone, password });
            unavailableClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var protectedResponse = await unavailableClient.GetAsync(customers);
            Require(live.StatusCode == OK && ready.StatusCode == ServiceUnavailable && login.StatusCode == ServiceUnavailable &&
                protectedResponse.StatusCode == ServiceUnavailable,
                $"Expected 200/503/503/503 with PostgreSQL unavailable, got {live.StatusCode}/{ready.StatusCode}/{login.StatusCode}/{protectedResponse.StatusCode}.");
            Console.WriteLine("PASS API: readiness, login, and token validation report a PostgreSQL outage.");
        }

        static WebApplicationBuilder CreateServerBuilder(string connectionString)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = [], EnvironmentName = "Production", ApplicationName = typeof(PetSpaApplication).Assembly.GetName().Name
            });
            builder.Configuration.Sources.Clear();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["Jwt:Issuer"] = "petspa-tests",
                ["Jwt:Audience"] = "petspa-tests-client",
                ["Jwt:SigningKey"] = "petspa-server-test-only-signing-key-0123456789"
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = new InMemoryKeyRepository());
            builder.Logging.SetMinimumLevel(LogLevel.Error);
            return builder;
        }

        static async Task<HttpClient> StartClientAsync(WebApplication app)
        {
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
                { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(30) };
        }

        async Task<(HttpStatusCode Status, string Text)[]> SubmitConcurrentlyAsync(
            string lockSql, object[] lockParameters, Func<Task<(HttpStatusCode Status, string Text)>> send,
            Func<Task<(HttpStatusCode Status, string Text)>>? sendOther = null)
        {
            await using var lockConnection = new NpgsqlConnection(connection);
            await lockConnection.OpenAsync();
            await using var transaction = await lockConnection.BeginTransactionAsync();
            await using var command = new NpgsqlCommand(lockSql, lockConnection, transaction);
            foreach (var value in lockParameters)
                command.Parameters.Add(new NpgsqlParameter { Value = value });
            await command.ExecuteNonQueryAsync();

            var requests = Task.WhenAll(send(), (sendOther ?? send)());
            var timer = Stopwatch.StartNew();
            var observedOverlap = false;
            try
            {
                // Đợi cả hai request thực sự đến PostgreSQL thay vì dựa vào thời gian sleep cố định.
                while (timer.Elapsed < TimeSpan.FromSeconds(15) && !requests.IsCompleted)
                {
                    if (await SqlAsync("""
                        SELECT count(*) FROM pg_stat_activity
                        WHERE datname = current_database() AND application_name = $1 AND wait_event_type = 'Lock'
                        """, testApplication) is >= 2L)
                    {
                        observedOverlap = true;
                        break;
                    }
                    await Task.Delay(50);
                }
            }
            finally
            {
                await transaction.RollbackAsync();
            }
            var results = await requests;
            Require(observedOverlap, "Expected both requests to wait on PostgreSQL locks before releasing the transaction.");
            return results;
        }

        async Task<(string Token, long Id)> LoginAsync(string phone, string role)
        {
            var result = await ExpectAsync(Post, "/api/auth/login", OK, body: new { phone, password });
            Require(result.GetProperty("role").GetString() == role, $"Login did not return the expected {role} role.");
            return (result.GetProperty("accessToken").GetString()!, Id(result.GetProperty("user")));
        }

        async Task<JsonElement> ExpectAsync(HttpMethod method, string path, HttpStatusCode expected, string? token = null,
            object? body = null, string? idempotencyKey = null)
        {
            var result = await SendAsync(method, path, token, body, idempotencyKey);
            Require(result.Status == expected, $"{method} {path} expected {(int)expected}, got {(int)result.Status}. {result.Text}");
            return (int)expected is >= 200 and < 300 && result.Text.Length != 0
                ? JsonSerializer.Deserialize<JsonElement>(result.Text)
                : default;
        }

        // GET kèm If-None-Match, trả mã trạng thái, ETag và body.
        async Task<(HttpStatusCode Status, string? ETag, string Text)> ConditionalGetAsync(string path, string token, string? etag)
        {
            using var request = new HttpRequestMessage(Get, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (etag is not null)
                request.Headers.TryAddWithoutValidation("If-None-Match", etag);
            using var response = await client.SendAsync(request);
            return (response.StatusCode, response.Headers.ETag?.ToString(), await response.Content.ReadAsStringAsync());
        }

        async Task<(HttpStatusCode Status, string Text)> SendAsync(HttpMethod method, string path, string? token = null,
            object? body = null, string? idempotencyKey = null)
        {
            using var request = new HttpRequestMessage(method, path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null)
                request.Content = JsonContent.Create(body);
            if (idempotencyKey is not null)
                request.Headers.Add("Idempotency-Key", idempotencyKey);
            using var response = await client.SendAsync(request);
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }

        static JsonElement Detail(JsonElement booking, long optionId) => booking.GetProperty("services").EnumerateArray()
            .Single(detail => detail.GetProperty("serviceOptionId").GetInt64() == optionId);

        static long Id(JsonElement row) => row.GetProperty("id").GetInt64();
        // Danh sách có thể là mảng hoặc trang { items, nextCursor }.
        static bool ContainsId(JsonElement list, long id)
            => (list.ValueKind == JsonValueKind.Object ? list.GetProperty("items") : list).EnumerateArray().Any(row => Id(row) == id);
        static string Range(DateTime from, DateTime to) => $"?startTime={from:O}&endTime={to:O}";

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        // Kiểm tra phản hồi lỗi theo định dạng ProblemDetails chung: status, code và traceId.
        static void RequireProblem(JsonElement problem, int status, string code, string scenario)
        {
            Require(problem.ValueKind == JsonValueKind.Object &&
                problem.TryGetProperty("status", out var actualStatus) && actualStatus.GetInt32() == status &&
                problem.TryGetProperty("code", out var actualCode) && actualCode.GetString() == code &&
                problem.TryGetProperty("traceId", out var traceId) && !string.IsNullOrEmpty(traceId.GetString()),
                $"{scenario}: expected ProblemDetails with status {status} and code {code}, got {problem}.");
        }
    }
}

internal sealed class InMemoryKeyRepository : IXmlRepository
{
    private readonly ConcurrentQueue<XElement> keys = new();

    public IReadOnlyCollection<XElement> GetAllElements() => keys.Select(key => new XElement(key)).ToArray();

    public void StoreElement(XElement element, string friendlyName) => keys.Enqueue(new XElement(element));
}
