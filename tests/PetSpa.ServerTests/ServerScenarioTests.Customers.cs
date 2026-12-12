using System.Text.Json;
using PetSpa.Modules.Customer.Contracts;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Use case Customer và Pet: lỗi ProblemDetails, kích hoạt tài khoản khách, hồ sơ, thú cưng, quyền sở hữu và ngừng hoạt động.
public sealed partial class ServerScenarioTests
{
    [Fact(Timeout = StepTimeout), Step(20)]
    public Task Customers_profiles_pets_and_ownership() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (desk, manager, staff) = (S.Desk, S.Manager, S.Staff);
        var invalidCustomer = await SendAsync(Post, Customers, desk, new { fullName = " ", phone = "123" });
        Require(invalidCustomer.Status == UnprocessableEntity,
            $"Invalid Customer profile should return 422, got {(int)invalidCustomer.Status}: {invalidCustomer.Text}");
        var validationProblem = JsonSerializer.Deserialize<JsonElement>(invalidCustomer.Text);
        RequireProblem(validationProblem, 422, "Unprocessable", "Customer validation");
        var validationErrors = validationProblem.GetProperty("errors");
        Require(validationErrors.GetProperty("FullName").GetArrayLength() > 0 &&
            validationErrors.GetProperty("Phone").GetArrayLength() > 0, "Customer returns validation errors for both fields.");
        var missingCustomer = await SendAsync(Get, $"{Customers}/987654321", desk);
        Require(missingCustomer.Status == NotFound, $"Missing customer should return 404, got {(int)missingCustomer.Status}.");
        RequireProblem(JsonSerializer.Deserialize<JsonElement>(missingCustomer.Text), 404, "ResourceNotFound", "Customer not found");
        var anonymous = await SendAsync(Get, Customers);
        RequireProblem(JsonSerializer.Deserialize<JsonElement>(anonymous.Text), 401, "Unauthorized", "Anonymous access");
        Console.WriteLine("PASS API errors: validation, not found and unauthorized responses share the ProblemDetails format.");
        var customerId = S.CustomerId = Id(await ExpectAsync(Post, Customers, Created, desk, new { fullName = "Pet owner", phone = CustomerPhone }));
        var otherId = S.OtherId = Id(await ExpectAsync(Post, Customers, Created, desk, new { fullName = "Other owner", phone = "0900000012" }));
        // Tìm theo một phần tên (không phân biệt hoa thường) hoặc một phần số điện thoại; ký tự đại diện được hiểu theo nghĩa đen.
        foreach (var (keyword, ids) in new (string, long[])[]
        {
            ("pet OWN", [customerId]), ("owner", [customerId, otherId]), ("0900000011", [customerId]),
            ("+84 900.000.012", [otherId]), ("00001", [customerId, otherId]), ("%", []), ("Pet_owner", []), ("nobody", [])
        })
        {
            var found = await ExpectAsync(Get, $"{Customers}?keyword={Uri.EscapeDataString(keyword)}", OK, desk);
            Require(found.GetProperty("items").EnumerateArray().Select(Id).SequenceEqual(ids),
                $"Customer search for '{keyword}' returned {found}.");
        }
        var searchPage = await ExpectAsync(Get, $"{Customers}?keyword=owner&pageSize=1", OK, desk);
        var searchCursor = Uri.EscapeDataString(searchPage.GetProperty("nextCursor").GetString()!);
        Require(Id((await ExpectAsync(Get, $"{Customers}?keyword=owner&pageSize=1&cursor={searchCursor}", OK, desk))
            .GetProperty("items").EnumerateArray().Single()) == otherId, "Customer search pages through the matches.");
        await ExpectAsync(Get, $"{Customers}?keyword={new string('x', 151)}", BadRequest, desk);
        Console.WriteLine("PASS CUS-01: the front desk finds customers by name or phone.");
        var petId = S.PetId = Id(await ExpectAsync(Post, $"{Customers}/{customerId}/pets", Created, desk,
            new { name = "Pixel", species = "DOG", weight = 4, height = 25 }));
        var activation = await ExpectAsync(Post, $"/api/auth/customers/{customerId}/activation", OK, desk);
        var activationToken = activation.GetProperty("activationToken").GetString();
        await ExpectAsync(Post, "/api/auth/register", BadRequest,
            body: new { phone = "0900000012", password = Password, activationToken });
        var registration = new { phone = CustomerPhone, password = Password, activationToken };
        var registrations = await Task.WhenAll(
            SendAsync(Post, "/api/auth/register", body: registration), SendAsync(Post, "/api/auth/register", body: registration));
        Require(registrations.Select(result => result.Status).Order().SequenceEqual([Created, Conflict]),
            $"Concurrent activation should create one account and reject the replay, got {registrations[0].Status}/{registrations[1].Status}.");
        Require(await SqlAsync("SELECT count(*) FROM petspa_auth.accounts WHERE customer_id = $1", customerId) is 1L,
            "Concurrent registration persists exactly one account for the customer.");
        var (customer, accountId) = await LoginAsync(CustomerPhone, "customer");
        S.Customer = customer;
        Require(accountId == customerId, "Activation links the new account to the existing customer.");
        var customerProfile = await ExpectAsync(Get, $"{Customers}/{customerId}", OK, customer);
        Require(Id(customerProfile) == customerId && customerProfile.GetProperty("fullName").GetString() == "Pet owner",
            "The Customer endpoint returns the requested profile and name.");
        await ExpectAsync(Get, $"{Customers}/{otherId}", Forbidden, customer);
        Require(Id(await ExpectAsync(Get, $"/api/pets/{petId}", OK, customer)) == petId,
            "The owner can retrieve the pet created through the API.");
        var customerContract = Integrations.GetRequiredService<ICustomerModule>();
        var ownerAndPet = await customerContract.GetBookingCustomerAsync(customerId, petId, server.Token);
        Require(ownerAndPet is { Species: "DOG", WeightKg: 4m } &&
            ownerAndPet.CustomerId == customerId && ownerAndPet.PetId == petId &&
            await customerContract.GetBookingCustomerAsync(otherId, petId, server.Token) is null,
            "Customer's PostgreSQL contract returns the correct owner and pet and rejects a mismatched owner.");
        Require(ContainsId(await ExpectAsync(Get, Customers, OK, desk), customerId) &&
            ContainsId(await ExpectAsync(Get, $"{Customers}/{customerId}/pets", OK, customer), petId),
            "The receptionist opens the customer list and the signed-in owner opens their own pets.");
        var profilePath = $"{Customers}/{customerId}";
        await ExpectAsync(Patch, profilePath, Forbidden, customer, new { status = "INACTIVE" });
        Require((await ExpectAsync(Patch, profilePath, OK, customer, new { fullName = "Pet owner updated" }))
            .GetProperty("fullName").GetString() == "Pet owner updated", "The customer can update their own profile.");
        // D-17: đổi số hồ sơ thì số đăng nhập đổi theo, phiên đang dùng vẫn hợp lệ; số của tài khoản khác bị từ chối.
        const string newPhone = "0900000021";
        await ExpectAsync(Patch, profilePath, Conflict, customer, new { phone = "0900000004" });
        Require((await ExpectAsync(Get, profilePath, OK, customer)).GetProperty("phone").GetString() == CustomerPhone,
            "A phone used by another account leaves the profile unchanged.");
        await ExpectAsync(Patch, profilePath, OK, customer, new { phone = "+84900000021" });
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = CustomerPhone, password = Password });
        Require((await LoginAsync(newPhone, "customer")).Id == customerId, "The customer signs in with the new phone.");
        await ExpectAsync(Patch, profilePath, OK, desk, new { phone = CustomerPhone });
        Require(await SqlAsync("SELECT login_phone FROM petspa_auth.accounts WHERE customer_id = $1", customerId) is CustomerPhone,
            "A phone change by the front desk also updates the login phone.");
        // Khách chưa có tài khoản đổi số bình thường.
        await ExpectAsync(Patch, $"{Customers}/{otherId}", OK, desk, new { phone = newPhone });
        await ExpectAsync(Patch, $"{Customers}/{otherId}", OK, desk, new { phone = "0900000012" });
        Console.WriteLine("PASS D-17: profile phone and login phone change together.");
        var petPath = $"/api/pets/{petId}";
        await ExpectAsync(Patch, petPath, Forbidden, customer, new { name = "Forbidden change", specialNote = (string?)null });
        Require((await ExpectAsync(Patch, petPath, OK, desk, new { name = "Pixel updated" }))
            .GetProperty("name").GetString() == "Pixel updated", "The receptionist can edit the pet profile.");
        await ExpectAsync(Patch, petPath, Forbidden, customer, new { specialNote = "Forbidden note" });
        // BR-CUS-08, BR-OPS-11 (D-22): lễ tân và quản lý ghi specialNote; nhân viên và admin vẫn bị từ chối.
        await ExpectAsync(Patch, petPath, Forbidden, staff, new { specialNote = "Staff role probe" });
        await ExpectAsync(Patch, petPath, Forbidden, S.Admin, new { specialNote = "Admin probe" });
        Require((await ExpectAsync(Patch, petPath, OK, manager, new { specialNote = "Manager note" }))
            .GetProperty("specialNote").GetString() == "Manager note", "The manager can write the care note.");
        Require((await ExpectAsync(Patch, petPath, OK, manager, new { name = "Pixel updated" }))
            .GetProperty("name").GetString() == "Pixel updated", "The manager can edit other pet fields.");
        await ExpectAsync(Post, $"{Customers}/{otherId}/pets", Forbidden, staff,
            new { name = "Noted pet", species = "CAT", specialNote = (string?)null });
        await ExpectAsync(Post, $"{Customers}/{otherId}/pets", Forbidden, S.Admin,
            new { name = "Noted pet", species = "CAT", specialNote = (string?)null });
        Require(await SqlAsync("SELECT count(*) FROM customer.pet WHERE name = 'Noted pet'") is 0L,
            "A forbidden caller stops pet creation before anything is saved.");
        Require((await ExpectAsync(Patch, petPath, OK, desk, new { specialNote = "Sensitive skin" }))
            .GetProperty("specialNote").GetString() == "Sensitive skin" &&
            (await ExpectAsync(Get, petPath, OK, customer)).GetProperty("specialNote").GetString() == "Sensitive skin",
            "The receptionist's care note is visible to the pet owner.");
        Console.WriteLine("PASS AUTH-01, CUS-01 to CUS-04, CUS-06: unified login, activation, profile and pet flows.");
        Console.WriteLine("PASS Integration Customer: owner and pet join for Booking.");
        Console.WriteLine("PASS API Customer: create validation, own profile and pet, and cross-owner denial.");
        Console.WriteLine("PASS Auth and Customer: activation, login, ownership, and last-admin protection.");
    });

    // Chạy sau phần Billing như kịch bản gốc: cần tùy chọn dịch vụ và booking mẫu.
    [Fact(Timeout = StepTimeout), Step(150)]
    public Task Customers_deactivation_keeps_booking_history() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (desk, manager, otherId) = (S.Desk, S.Manager, S.OtherId);
        var otherPet = Id(await ExpectAsync(Post, $"{Customers}/{otherId}/pets", Created, desk,
            new { name = "Spare pet", species = "DOG", weight = 4, height = 25 }));
        var otherBookingBody = S.BookingBody with { CustomerId = otherId, PetId = otherPet, ServiceOptionIds = [S.FirstOption] };
        var retainedBooking = Id(await ExpectAsync(Post, Bookings, Created, desk, otherBookingBody));
        Require((await ExpectAsync(Patch, $"/api/pets/{otherPet}", OK, desk, new { status = "INACTIVE" }))
            .GetProperty("status").GetString() == "INACTIVE", "The receptionist can deactivate the pet.");
        await ExpectAsync(Post, Bookings, BadRequest, desk, otherBookingBody);
        Require((await ExpectAsync(Patch, $"{Customers}/{otherId}", OK, manager, new { status = "INACTIVE" }))
            .GetProperty("status").GetString() == "INACTIVE" &&
            Id(await ExpectAsync(Get, $"{Bookings}/{retainedBooking}", OK, desk)) == retainedBooking,
            "Deactivating the customer preserves the existing booking history.");
        await ExpectAsync(Delete, $"{Bookings}/{retainedBooking}", NoContent, desk);
        Console.WriteLine("PASS CUS-05: deactivation denies new booking and retains the previous booking.");
    });
}
