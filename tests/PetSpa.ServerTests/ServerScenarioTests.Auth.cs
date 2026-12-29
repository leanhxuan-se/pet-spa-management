using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Npgsql;
using PetSpa.SharedKernel.Application.Authentication;
using static System.Net.Http.HttpMethod;
using static System.Net.HttpStatusCode;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Use case Auth: phân quyền tuyến, health, đăng nhập, sự cố PostgreSQL, bảo vệ quản trị viên cuối cùng, đăng xuất và khóa tạm.
public sealed partial class ServerScenarioTests
{
    [Fact(Timeout = StepTimeout), Step(10)]
    public Task Auth_routes_health_login_and_last_admin() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        // Mọi tuyến đã đăng ký phải cho phép ẩn danh có chủ đích hoặc dùng chính sách có tên (không RequireRole, không lambda).
        var unnamedRoutes = ((IEndpointRouteBuilder)server.App).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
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
        await ExpectAsync(Get, Customers, Unauthorized);
        Console.WriteLine("PASS API: health payload and protected routes on the production pipeline.");
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = ManagerPhone, password = "wrong-password" });
        await ExpectAsync(Post, "/api/auth/login", BadRequest, body: new { phone = ManagerPhone, password = Password, role = "admin" });

        const string managerHash = "SELECT password_hash FROM petspa_auth.accounts WHERE login_phone = '0900000002'";
        var oldHash = (string?)await SqlAsync(managerHash);
        (S.Manager, _) = await LoginAsync(ManagerPhone, "manager");
        Require(oldHash is not null && await SqlAsync(managerHash) is string hash && hash != oldHash,
            "Successful login upgrades the legacy password hash in PostgreSQL.");
        (S.Admin, S.AdminId) = await LoginAsync("0900000001", "admin");
        (S.Desk, _) = await LoginAsync("0900000003", "receptionist");
        (S.Staff, S.StaffId) = await LoginAsync("0900000004", "staff");
        await TestDatabaseOutageAsync(S.Manager);
        await ExpectAsync(Patch, $"/api/auth/staff-accounts/{S.AdminId}", Conflict, S.Admin, new { isEnabled = false });
        var accountGuard = Integrations.GetRequiredService<IStaffAccountGuard>();
        await using (var guardConnection = await server.OpenConnectionAsync())
        {
            await using var guardTransaction = await guardConnection.BeginTransactionAsync(server.Token);
            Require(!await accountGuard.CanDeactivateAdminAsync(S.AdminId, guardTransaction, server.Token) &&
                await accountGuard.CanDeactivateAdminAsync(S.StaffId, guardTransaction, server.Token),
                "The Auth guard combines persisted accounts with Operation roles and protects the last enabled administrator.");
        }
        Console.WriteLine("PASS Integration Auth: enabled account and staff profile guard.");
        Console.WriteLine("PASS API Auth: login response, malformed input, and last-admin protection.");
    });

    // Chạy sau cùng vì đăng xuất thu hồi token khách mà các bước trước dùng.
    [Fact(Timeout = StepTimeout), Step(160)]
    public Task Auth_logout_and_lockout() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var bookingPath = S.BookingPath;
        var (secondDevice, _) = await LoginAsync(CustomerPhone, "customer");
        Require(secondDevice != S.Customer, "The two logins issue distinct sessions.");
        await ExpectAsync(Get, bookingPath, OK, secondDevice);
        await ExpectAsync(Post, "/api/auth/logout", NoContent, S.Customer);
        await ExpectAsync(Get, bookingPath, Unauthorized, S.Customer);
        await ExpectAsync(Get, bookingPath, Unauthorized, secondDevice);
        var (freshToken, _) = await LoginAsync(CustomerPhone, "customer");
        await ExpectAsync(Get, bookingPath, OK, freshToken);
        Console.WriteLine("PASS Auth: logout revokes both sessions and fresh login restores access.");

        // Khóa tạm: đủ 5 lần sai liên tiếp thì mật khẩu đúng cũng bị từ chối, nhưng phiên đang dùng vẫn hợp lệ.
        for (var attempt = 0; attempt < 5; attempt++)
            await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = CustomerPhone, password = "Wrong-password-123" });
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = CustomerPhone, password = Password });
        await ExpectAsync(Get, bookingPath, OK, freshToken);
        Require(await SqlAsync(
                "SELECT locked_until_utc > now() AND failed_login_count = 0 FROM petspa_auth.accounts WHERE customer_id = $1",
                S.CustomerId) is true,
            "Five consecutive failures lock new logins and reset the counter.");
        Console.WriteLine("PASS Auth: repeated wrong passwords lock new logins without ending the active session.");

        // D-20: quầy cấp mã, khách tự đặt mật khẩu mới; mã dùng một lần, gỡ khóa tạm và thu hồi phiên cũ.
        const string resetPath = "/api/auth/password-reset";
        const string newPassword = "Customer-new-password!789";
        var issuePath = $"/api/auth/customers/{S.CustomerId}/password-reset";
        await ExpectAsync(Post, issuePath, Forbidden, freshToken);
        await ExpectAsync(Post, issuePath, Forbidden, S.Admin);
        await ExpectAsync(Post, $"/api/auth/customers/{S.OtherId}/password-reset", NotFound, S.Desk);
        var resetToken = (await ExpectAsync(Post, issuePath, OK, S.Desk)).GetProperty("resetToken").GetString();
        await ExpectAsync(Post, resetPath, BadRequest, body: new { phone = CustomerPhone, password = "short", resetToken });
        await ExpectAsync(Post, resetPath, BadRequest, body: new { phone = ManagerPhone, password = newPassword, resetToken });
        await ExpectAsync(Post, resetPath, BadRequest, body: new { phone = CustomerPhone, password = newPassword, resetToken = "invalid" });
        await ExpectAsync(Get, bookingPath, OK, freshToken);
        var resets = await Task.WhenAll(
            SendAsync(Post, resetPath, body: new { phone = CustomerPhone, password = newPassword, resetToken }),
            SendAsync(Post, resetPath, body: new { phone = CustomerPhone, password = newPassword, resetToken }));
        Require(resets.Select(result => result.Status).Order().SequenceEqual([NoContent, BadRequest]),
            $"A reset code works exactly once, got {resets[0].Status}/{resets[1].Status}.");
        await ExpectAsync(Get, bookingPath, Unauthorized, freshToken);
        await ExpectAsync(Post, "/api/auth/login", Unauthorized, body: new { phone = CustomerPhone, password = Password });
        var signedIn = await ExpectAsync(Post, "/api/auth/login", OK, body: new { phone = CustomerPhone, password = newPassword });
        await ExpectAsync(Get, bookingPath, OK, signedIn.GetProperty("accessToken").GetString());
        Console.WriteLine("PASS AUTH-05, CUS-08: a front-desk code resets the customer password once and revokes old sessions.");

        // BR-AUTH-11 (D-22): khách tự đổi mật khẩu; sai mật khẩu hiện tại bị từ chối, thành công thì token cũ hết hiệu lực.
        const string changePath = "/api/auth/change-password";
        const string changedPassword = "Customer-changed-password!321";
        var customerToken = signedIn.GetProperty("accessToken").GetString();
        await ExpectAsync(Post, changePath, Unauthorized, body: new { currentPassword = newPassword, newPassword = changedPassword });
        await ExpectAsync(Post, changePath, BadRequest, customerToken, new { currentPassword = "Wrong-password-123", newPassword = changedPassword });
        await ExpectAsync(Post, changePath, BadRequest, customerToken, new { currentPassword = newPassword, newPassword });
        await ExpectAsync(Post, changePath, NoContent, customerToken, new { currentPassword = newPassword, newPassword = changedPassword });
        await ExpectAsync(Get, bookingPath, Unauthorized, customerToken);
        await ExpectAsync(Post, "/api/auth/login", OK, body: new { phone = CustomerPhone, password = changedPassword });
        Console.WriteLine("PASS AUTH-06: a customer changes their own password and old sessions end.");
    });

    // BR-AUTH-11, BR-AUTH-12 (D-22): nhân sự tự xem/sửa hồ sơ và đổi mật khẩu của mình. Dùng nhân viên riêng để không
    // thu hồi token của các tài khoản mà bước khác còn dùng.
    [Fact(Timeout = StepTimeout), Step(165)]
    public Task Auth_staff_self_service() => StepAsync(TestContext.Current.CancellationToken, async () =>
    {
        var (manager, desk, admin) = (S.Manager, S.Desk, S.Admin);
        var created = await ExpectAsync(Post, "/api/staff", Created, manager, new
        {
            fullName = "Self service", gender = "OTHER", email = "self@example.test", phone = "0900000031",
            position = "Groomer", role = "STAFF", status = "ACTIVE"
        });
        var selfId = Id(created);
        await ExpectAsync(Post, "/api/auth/staff-accounts", Created, manager, new { staffId = selfId, password = Password });
        var (token, _) = await LoginAsync("0900000031", "staff");

        // Mọi role nhân sự xem được hồ sơ của mình; chưa đăng nhập thì 401.
        await ExpectAsync(Get, "/api/me/profile", Unauthorized);
        Require(Id(await ExpectAsync(Get, "/api/me/profile", OK, token)) == selfId, "A staff account reads its own profile.");
        await ExpectAsync(Get, "/api/me/profile", OK, manager);
        await ExpectAsync(Get, "/api/me/profile", OK, desk);
        await ExpectAsync(Get, "/api/me/profile", OK, admin);

        // Sửa hồ sơ của mình: chỉ trường liên hệ; role, trạng thái, chức vụ nằm ngoài hợp đồng.
        var updated = await ExpectAsync(Patch, "/api/me/profile", OK, token, new { fullName = "Self renamed", email = "self2@example.test" });
        Require(updated.GetProperty("fullName").GetString() == "Self renamed", "A staff account edits its own contact fields.");
        await ExpectAsync(Patch, "/api/me/profile", BadRequest, token, new { role = "MANAGER" });
        await ExpectAsync(Patch, "/api/me/profile", BadRequest, token, new { status = "INACTIVE" });
        await ExpectAsync(Patch, "/api/me/profile", BadRequest, token, new { position = "Boss" });
        await ExpectAsync(Patch, "/api/me/profile", BadRequest, token, new { });
        await ExpectAsync(Patch, "/api/me/profile", BadRequest, token, new { email = "not-an-email" });
        await ExpectAsync(Patch, "/api/me/profile", Conflict, token, new { phone = "0900000003" });
        await ExpectAsync(Patch, "/api/me/profile", OK, token, new { phone = "0900000032" });
        Require(await SqlAsync("SELECT login_phone FROM petspa_auth.accounts WHERE staff_id = $1", selfId) is "0900000032",
            "Changing the own phone also changes the login phone.");

        // Đổi mật khẩu: mật khẩu hiện tại bắt buộc đúng, thành công thì token cũ hết hiệu lực.
        const string changePath = "/api/auth/change-password";
        const string changedPassword = "Staff-changed-password!654";
        await ExpectAsync(Post, changePath, BadRequest, token, new { currentPassword = "Wrong-password-123", newPassword = changedPassword });
        await ExpectAsync(Post, changePath, NoContent, token, new { currentPassword = Password, newPassword = changedPassword });
        await ExpectAsync(Get, "/api/me/profile", Unauthorized, token);
        await ExpectAsync(Post, "/api/auth/login", OK, body: new { phone = "0900000032", password = changedPassword });
        Console.WriteLine("PASS AUTH-06, OPS-21: staff read and edit their own profile and change their own password.");
    });

    // Một API thứ hai trỏ tới cổng không có PostgreSQL: liveness vẫn 200, còn readiness, đăng nhập và xác thực token trả 503.
    private async Task TestDatabaseOutageAsync(string token)
    {
        var cancellationToken = server.Token;
        using var unavailablePort = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        unavailablePort.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var unavailableConnection = new NpgsqlConnectionStringBuilder
        {
            Host = IPAddress.Loopback.ToString(), Port = ((IPEndPoint)unavailablePort.LocalEndPoint!).Port,
            Database = "petspa_unavailable", Username = "petspa_test", Timeout = 2, SslMode = SslMode.Disable
        };
        await using var unavailableApp = PetSpaApplication.Build(ServerFixture.CreateServerBuilder(unavailableConnection.ConnectionString));
        using var unavailableClient = await ServerFixture.StartClientAsync(unavailableApp, cancellationToken);
        using var live = await unavailableClient.GetAsync("/health", cancellationToken);
        using var ready = await unavailableClient.GetAsync("/health/ready", cancellationToken);
        using var login = await unavailableClient.PostAsJsonAsync("/api/auth/login",
            new { phone = ManagerPhone, password = Password }, cancellationToken);
        unavailableClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var protectedResponse = await unavailableClient.GetAsync(Customers, cancellationToken);
        Require(live.StatusCode == OK && ready.StatusCode == ServiceUnavailable && login.StatusCode == ServiceUnavailable &&
            protectedResponse.StatusCode == ServiceUnavailable,
            $"Expected 200/503/503/503 with PostgreSQL unavailable, got {live.StatusCode}/{ready.StatusCode}/{login.StatusCode}/{protectedResponse.StatusCode}.");

        // PostgreSQL đóng các kết nối đang nằm trong pool: readiness phải phát hiện ra, rồi báo lại 200 bằng kết nối mới.
        const string application = "petspa-readiness-test";
        var pooledConnection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ServerFixture.ConnectionVariable))
            { ApplicationName = application };
        await using var pooledApp = PetSpaApplication.Build(ServerFixture.CreateServerBuilder(pooledConnection.ConnectionString));
        using var pooledClient = await ServerFixture.StartClientAsync(pooledApp, cancellationToken);
        var beforeCut = await ReadyAsync();
        Require(await SqlAsync("SELECT count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE application_name = $1", application) is > 0L,
            "The readiness check left a pooled connection to close.");
        var afterCut = await ReadyAsync();
        var recovered = await ReadyAsync();
        Require((beforeCut, afterCut, recovered) == (OK, ServiceUnavailable, OK),
            $"Expected readiness 200/503/200 around a closed connection, got {beforeCut}/{afterCut}/{recovered}.");
        Console.WriteLine("PASS API: readiness, login, and token validation report a PostgreSQL outage.");

        async Task<HttpStatusCode> ReadyAsync()
        {
            using var response = await pooledClient.GetAsync("/health/ready", cancellationToken);
            return response.StatusCode;
        }
    }
}
