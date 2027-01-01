// Hợp đồng API không cần PostgreSQL: openapi.yaml khớp các tuyến, hạn mức đăng nhập theo IP sau proxy, định dạng lỗi và log.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace PetSpa.ServerTests;

// Kiểm tra hợp đồng HTTP mà không cần PostgreSQL: openapi.yaml khớp với code, và giới hạn theo IP sau reverse proxy.
public sealed class ApiContractTests
{
    private const string NoDatabase = "Host=127.0.0.1;Port=1;Database=unused;Username=unused";

    [Fact]
    public async Task OpenApi_file_matches_the_mapped_endpoints()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = PetSpaApplication.Build(ServerFixture.CreateServerBuilder(NoDatabase));
        await app.StartAsync(ct);
        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var generated = Operations(await provider.GetOpenApiDocumentAsync(ct));
        var published = Operations(await ReadPublishedAsync(ct));

        Assert.Equal(generated.Keys.Order(), published.Keys.Order());

        var differences = new List<string>();
        foreach (var (name, code) in generated)
        {
            var file = published[name];
            Compare(name, "query", QueryNames(code), QueryNames(file));
            Compare(name, "body", Fields(code.Operation.RequestBody?.Content), Fields(file.Operation.RequestBody?.Content));
            Compare(name, "anonymous", [IsAnonymous(code.Operation, false)], [IsAnonymous(file.Operation, true)]);

            // Mã thành công phải trùng; mã lỗi khai trong code phải có trong tệp (tệp được phép ghi đầy đủ hơn).
            var codeResponses = code.Operation.Responses ?? [];
            var fileResponses = file.Operation.Responses ?? [];
            Compare(name, "success", codeResponses.Keys.Where(IsSuccess), fileResponses.Keys.Where(IsSuccess));
            Compare(name, "errors", codeResponses.Keys.Except(fileResponses.Keys), []);
            foreach (var status in codeResponses.Keys.Where(IsSuccess).Intersect(fileResponses.Keys))
                Compare(name, status, Fields(codeResponses[status].Content), Fields(fileResponses[status].Content));
        }

        Assert.True(differences.Count == 0, "openapi.yaml differs from the code:\n" + string.Join('\n', differences));

        void Compare(string operation, string part, IEnumerable<string> code, IEnumerable<string> file)
        {
            var onlyCode = code.Except(file).ToArray();
            var onlyFile = file.Except(code).ToArray();
            if (onlyCode.Length + onlyFile.Length > 0)
                differences.Add($"{operation} {part}: only in code [{string.Join(", ", onlyCode)}], only in file [{string.Join(", ", onlyFile)}]");
        }
    }

    // Azure App Service chuyển tiếp request qua proxy, nên mọi client có chung địa chỉ kết nối. Biến môi trường
    // ASPNETCORE_FORWARDEDHEADERS_ENABLED=true giúp API lấy IP thật từ X-Forwarded-For (README, mục Azure).
    [Theory]
    [InlineData(true, HttpStatusCode.BadRequest)]
    [InlineData(false, HttpStatusCode.TooManyRequests)]
    public async Task Clients_behind_a_proxy_have_separate_login_limits(bool forwardedHeaders, HttpStatusCode secondClient)
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = ServerFixture.CreateServerBuilder(NoDatabase);
        builder.Configuration["FORWARDEDHEADERS_ENABLED"] = forwardedHeaders.ToString();
        await using var app = PetSpaApplication.Build(builder);
        await app.StartAsync(ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        // Body rỗng bị từ chối trước khi đọc database nhưng vẫn tính vào hạn mức 30 lần mỗi phút.
        for (var attempt = 0; attempt < 30; attempt++)
            Assert.Equal(HttpStatusCode.BadRequest, await LoginAsync("203.0.113.10"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync("203.0.113.10"));
        Assert.Equal(secondClient, await LoginAsync("203.0.113.20"));

        async Task<HttpStatusCode> LoginAsync(string address)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = new StringContent("{}", MediaTypeHeaderValue.Parse("application/json"))
            };
            // Azure ghi địa chỉ kèm cổng vào cuối header.
            request.Headers.Add("X-Forwarded-For", $"{address}:50000");
            using var response = await client.SendAsync(request, ct);
            return response.StatusCode;
        }
    }

    // Lỗi do middleware trả ra cũng có thông điệp để client hiển thị, như lỗi do module trả ra.
    [Fact]
    public async Task Problems_from_the_middleware_have_a_detail()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = PetSpaApplication.Build(ServerFixture.CreateServerBuilder(NoDatabase));
        await app.StartAsync(ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var unauthorized = await client.GetAsync("/api/bookings", ct);
        ApiAssert.RequireProblem(await ReadAsync(unauthorized), 401, "Unauthorized", "Request without a token");

        HttpResponseMessage login;
        do
            login = await client.PostAsJsonAsync("/api/auth/login", new { }, ct);
        while (login.StatusCode == HttpStatusCode.BadRequest);
        ApiAssert.RequireProblem(await ReadAsync(login), 429, "RateLimited", "Login over the limit");

        Task<JsonElement> ReadAsync(HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>(ct);
    }

    // Từ khóa tìm khách có thể là số điện thoại nên không được nằm trong log, kể cả khi server không có cấu hình Logging (BR-GEN-08).
    [Fact]
    public async Task Request_logs_do_not_contain_the_query_string()
    {
        var ct = TestContext.Current.CancellationToken;
        var builder = ServerFixture.CreateServerBuilder(NoDatabase);
        using var logs = new CapturedLogs();
        builder.Logging.SetMinimumLevel(LogLevel.Information).AddProvider(logs);
        await using var app = PetSpaApplication.Build(builder);
        await app.StartAsync(ct);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync("/health?keyword=0901234567", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(logs.Messages, message => message.StartsWith("GET /health -> 200", StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains("0901234567", StringComparison.Ordinal));
    }

    private static async Task<OpenApiDocument> ReadPublishedAsync(CancellationToken ct)
    {
        var settings = new OpenApiReaderSettings();
        settings.AddYamlReader();
        await using var file = File.OpenRead(Path.Combine(RepositoryRoot(), "openapi.yaml"));
        var result = await OpenApiDocument.LoadAsync(file, "yaml", settings, ct);
        Assert.Empty(result.Diagnostic?.Errors ?? []);
        return result.Document!;
    }

    private sealed class CapturedLogs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Enqueue(formatter(state, exception));

        public void Dispose()
        {
        }
    }

    private static string RepositoryRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    private static Dictionary<string, (IOpenApiPathItem Path, OpenApiOperation Operation)> Operations(OpenApiDocument document)
        => document.Paths.SelectMany(path => (path.Value.Operations ?? [])
            .Select(operation => (Name: $"{operation.Key} {path.Key}", Value: (path.Value, operation.Value))))
            .ToDictionary(item => item.Name, item => item.Value);

    private static IEnumerable<string> QueryNames((IOpenApiPathItem Path, OpenApiOperation Operation) item)
        => (item.Path.Parameters ?? []).Concat(item.Operation.Parameters ?? [])
            .Where(parameter => parameter.In == ParameterLocation.Query).Select(parameter => parameter.Name!);

    // Tài liệu sinh từ code chỉ khai security cho tuyến cần đăng nhập; tệp khai mặc định cần đăng nhập và ghi [] cho tuyến ẩn danh.
    private static string IsAnonymous(OpenApiOperation operation, bool securedByDefault)
        => (operation.Security is null ? !securedByDefault : operation.Security.Count == 0).ToString();

    private static bool IsSuccess(string status) => status.StartsWith('2');

    // Liệt kê đường dẫn của mọi trường trong body, ví dụ ".items[].id".
    private static HashSet<string> Fields(IDictionary<string, OpenApiMediaType>? content)
    {
        var fields = new HashSet<string>();
        Collect(content?.Values.FirstOrDefault()?.Schema, string.Empty, 0);
        return fields;

        void Collect(IOpenApiSchema? schema, string path, int depth)
        {
            if (schema is null || depth > 6)
                return;
            foreach (var part in (schema.AllOf ?? []).Concat(schema.OneOf ?? []).Concat(schema.AnyOf ?? []))
                Collect(part, path, depth);
            Collect(schema.Items, path + "[]", depth + 1);
            foreach (var (name, property) in schema.Properties ?? new Dictionary<string, IOpenApiSchema>())
            {
                fields.Add($"{path}.{name}");
                Collect(property, $"{path}.{name}", depth + 1);
            }
        }
    }
}
