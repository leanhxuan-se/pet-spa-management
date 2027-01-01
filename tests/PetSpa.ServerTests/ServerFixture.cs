using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Npgsql;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

[CollectionDefinition(Name, DisableParallelization = true)]
[TestClassOrderer(typeof(ScenarioFirstOrderer))]
public sealed class ServerCollection : ICollectionFixture<ServerFixture>
{
    internal const string Name = "PetSpa server on PostgreSQL";
}

// Khởi động API một lần cho cả lần chạy: áp dụng migration, ghi dữ liệu mẫu, mở HttpClient và kết nối PostgreSQL.
// Database lấy từ PETSPA_TEST_CONNECTION; không đặt biến này thì mọi bước được đánh dấu skipped.
public sealed class ServerFixture : IAsyncLifetime
{
    internal const string ConnectionVariable = "PETSPA_TEST_CONNECTION";
    internal const string Password = "PetSpa-server-tests-only!234";
    private const string TestApplication = "petspa-server-api-tests";

    private readonly string? connection = Environment.GetEnvironmentVariable(ConnectionVariable) is { } value
        && !string.IsNullOrWhiteSpace(value) ? value : null;
    private WebApplication? app;
    private NpgsqlConnection? db;
    private HttpClient? client;
    private AsyncServiceScope integrationScope;
    private string? failedStep;

    internal WebApplication App => app!;
    internal ApiClient Api { get; private set; } = null!;
    // Scope dùng chung để lấy contract và repository của module khi kiểm tra tích hợp.
    internal IServiceProvider Integrations => integrationScope.ServiceProvider;
    internal NpgsqlConnection Database => db!;
    internal ScenarioState State { get; } = new();
    // Token hủy của bước đang chạy (TestContext.Current.CancellationToken), dùng cho mọi request và câu lệnh SQL.
    internal CancellationToken Token { get; private set; }

    public async ValueTask InitializeAsync()
    {
        if (connection is null)
            return;

        var cancellationToken = TestContext.Current.CancellationToken;
        var serverConnection = new NpgsqlConnectionStringBuilder(connection) { ApplicationName = TestApplication };
        app = PetSpaApplication.Build(CreateServerBuilder(serverConnection.ConnectionString));
        db = new NpgsqlConnection(connection);
        await db.OpenAsync(cancellationToken);
        await DatabaseFixture.PrepareAsync(app.Services, db, Password, cancellationToken);
        client = await StartClientAsync(app, cancellationToken);
        Api = new ApiClient(client);
        integrationScope = app.Services.CreateAsyncScope();
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await integrationScope.DisposeAsync();
            client?.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
        if (db is not null)
            await db.DisposeAsync();
    }

    // Chạy một bước kịch bản. Bước trước thất bại thì các bước sau dừng ngay vì thiếu dữ liệu đầu vào.
    internal async Task RunStepAsync(string step, CancellationToken cancellationToken, Func<Task> body)
    {
        Assert.SkipWhen(connection is null,
            $"Set {ConnectionVariable} to a fresh disposable PostgreSQL database to run the server scenarios.");
        if (failedStep is not null)
            throw new InvalidOperationException($"Not run because the earlier step {failedStep} failed.");

        Token = cancellationToken;
        try
        {
            await body();
        }
        catch
        {
            failedStep = step;
            throw;
        }
    }

    // Chạy một test độc lập, không nằm trong chuỗi kịch bản: thất bại không làm dừng các bước khác.
    internal async Task RunIndependentAsync(CancellationToken cancellationToken, Func<Task> body)
    {
        Assert.SkipWhen(connection is null,
            $"Set {ConnectionVariable} to a fresh disposable PostgreSQL database to run the server scenarios.");
        Token = cancellationToken;
        await body();
    }

    // Mở một kết nối riêng tới database test, dùng khi test cần giao dịch của chính nó.
    internal async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var opened = new NpgsqlConnection(connection);
        await opened.OpenAsync(Token);
        return opened;
    }

    // Giữ khóa PostgreSQL, gửi hai request cùng lúc và chỉ nhả khóa khi cả hai đang chờ khóa.
    // Nhờ vậy hai request chắc chắn chồng lên nhau, không phụ thuộc máy chạy nhanh hay chậm.
    internal async Task<(HttpStatusCode Status, string Text)[]> SubmitConcurrentlyAsync(string lockSql, object[] lockParameters,
        Func<Task<(HttpStatusCode Status, string Text)>> first, Func<Task<(HttpStatusCode Status, string Text)>> second)
    {
        await using var lockConnection = await OpenConnectionAsync();
        await using var transaction = await lockConnection.BeginTransactionAsync(Token);
        await using var command = new NpgsqlCommand(lockSql, lockConnection, transaction);
        foreach (var value in lockParameters)
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        await command.ExecuteNonQueryAsync(Token);

        var requests = Task.WhenAll(first(), second());
        var timer = Stopwatch.StartNew();
        var overlapped = false;
        try
        {
            while (!overlapped && !requests.IsCompleted && timer.Elapsed < TimeSpan.FromSeconds(10))
            {
                overlapped = await SqlAsync("""
                    SELECT count(*) FROM pg_stat_activity
                    WHERE datname = current_database() AND application_name = $1 AND wait_event_type = 'Lock'
                    """, TestApplication) is >= 2L;
                if (!overlapped)
                    await Task.Delay(50, Token);
            }
        }
        finally
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }

        var results = await requests;
        Require(overlapped, "Expected both requests to wait on PostgreSQL locks at the same time.");
        return results;
    }

    internal Task<object?> SqlAsync(string sql, params object[] values) => DatabaseFixture.ScalarAsync(Database, Token, sql, values);

    // Cấu hình như môi trường Production, với khóa JWT thử nghiệm và kho khóa Data Protection trong bộ nhớ.
    internal static WebApplicationBuilder CreateServerBuilder(string connectionString)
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

    internal static async Task<HttpClient> StartClientAsync(WebApplication app, CancellationToken cancellationToken)
    {
        await app.StartAsync(cancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(30) };
    }
}

internal sealed class InMemoryKeyRepository : IXmlRepository
{
    private readonly ConcurrentQueue<XElement> keys = new();

    public IReadOnlyCollection<XElement> GetAllElements() => keys.Select(key => new XElement(key)).ToArray();

    public void StoreElement(XElement element, string friendlyName) => keys.Enqueue(new XElement(element));
}
