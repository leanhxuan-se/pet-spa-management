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
        Require(!await accountGuard.CanDeactivateAdminAsync(S.AdminId, server.Token) &&
            await accountGuard.CanDeactivateAdminAsync(S.StaffId, server.Token),
            "The Auth guard combines persisted accounts with Operation roles and protects the last enabled administrator.");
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
        Console.WriteLine("PASS API: readiness, login, and token validation report a PostgreSQL outage.");
    }
}
