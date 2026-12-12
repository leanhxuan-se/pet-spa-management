using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;

// Kịch bản API đầy đủ chạy trên PostgreSQL thật, từ đăng nhập, khách, danh mục, booking, vận hành đến hóa đơn (E2E-01).
// Mỗi use case nằm trong một file ServerScenarioTests.<UseCase>.cs. Các bước dùng chung dữ liệu do bước trước tạo
// (mã khách, booking, phiên, hóa đơn) qua ServerFixture.State, nên chạy tuần tự theo [Step] trong cùng một collection.
[assembly: CaptureConsole]

namespace PetSpa.ServerTests;

[Collection(ServerCollection.Name)]
[TestMethodOrderer(typeof(StepOrderer))]
public sealed partial class ServerScenarioTests(ServerFixture server)
{
    private const int StepTimeout = 5 * 60 * 1000;
    private const string Password = ServerFixture.Password;
    private const string ManagerPhone = "0900000002";
    private const string CustomerPhone = "0900000011";
    private const string Customers = "/api/customers";
    private const string Bookings = "/api/bookings";
    private const string Sessions = "/api/service-sessions";
    private const string Invoices = "/api/invoices";
    private const string ManagerAccount = "(SELECT id FROM petspa_auth.accounts WHERE login_phone = '0900000002')";
    private const string DeskAccount = "(SELECT id FROM petspa_auth.accounts WHERE login_phone = '0900000003')";

    private ScenarioState S => server.State;
    private IServiceProvider Integrations => server.Integrations;

    private Task StepAsync(CancellationToken cancellationToken, Func<Task> body, [CallerMemberName] string step = "")
        => server.RunStepAsync(step, cancellationToken, body);

    private Task<JsonElement> ExpectAsync(HttpMethod method, string path, HttpStatusCode expected, string? token = null,
        object? body = null, string? idempotencyKey = null)
        => server.Api.ExpectAsync(method, path, expected, token, body, idempotencyKey, server.Token);

    private Task<(HttpStatusCode Status, string Text)> SendAsync(HttpMethod method, string path, string? token = null,
        object? body = null, string? idempotencyKey = null)
        => server.Api.SendAsync(method, path, token, body, idempotencyKey, server.Token);

    private Task<(HttpStatusCode Status, string? ETag, string Text)> ConditionalGetAsync(string path, string token, string? etag)
        => server.Api.ConditionalGetAsync(path, token, etag, server.Token);

    private Task<(string Token, long Id)> LoginAsync(string phone, string role)
        => server.Api.LoginAsync(phone, Password, role, server.Token);

    private Task<object?> SqlAsync(string sql, params object[] values) => server.SqlAsync(sql, values);

    private Task<(HttpStatusCode Status, string Text)[]> SubmitConcurrentlyAsync(string lockSql, object[] lockParameters,
        Func<Task<(HttpStatusCode Status, string Text)>> send, Func<Task<(HttpStatusCode Status, string Text)>>? sendOther = null)
        => server.SubmitConcurrentlyAsync(lockSql, lockParameters, send, sendOther);

    // Tùy chọn dịch vụ cho chó 1-10 kg của dịch vụ tạo ở bước Catalog; mã dịch vụ nằm trên đường dẫn.
    private static object Option(decimal unitPrice, int durationMinutes) => new
        { unitPrice, species = "DOG", minWeight = 1, maxWeight = 10, durationMinutes };

    // Đường dẫn tùy chọn lồng dưới dịch vụ tạo ở bước Catalog.
    private string OptionsPath => $"/api/services/{S.ServiceId}/options";
}
