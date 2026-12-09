using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using static PetSpa.ServerTests.ApiAssert;

namespace PetSpa.ServerTests;

// Gửi request HTTP tới API đang chạy trên Kestrel và đọc phản hồi; dùng chung cho mọi bước kịch bản.
internal sealed class ApiClient(HttpClient client)
{
    internal async Task<(HttpStatusCode Status, string Text)> SendAsync(HttpMethod method, string path, string? token,
        object? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await client.SendAsync(request, cancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    // Gửi request, yêu cầu đúng mã trạng thái và trả JSON khi thành công có body.
    internal async Task<JsonElement> ExpectAsync(HttpMethod method, string path, HttpStatusCode expected, string? token,
        object? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var result = await SendAsync(method, path, token, body, idempotencyKey, cancellationToken);
        Require(result.Status == expected, $"{method} {path} expected {(int)expected}, got {(int)result.Status}. {result.Text}");
        return (int)expected is >= 200 and < 300 && result.Text.Length != 0
            ? JsonSerializer.Deserialize<JsonElement>(result.Text)
            : default;
    }

    // GET kèm If-None-Match, trả mã trạng thái, ETag và body.
    internal async Task<(HttpStatusCode Status, string? ETag, string Text)> ConditionalGetAsync(string path, string token,
        string? etag, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (etag is not null)
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        using var response = await client.SendAsync(request, cancellationToken);
        return (response.StatusCode, response.Headers.ETag?.ToString(), await response.Content.ReadAsStringAsync(cancellationToken));
    }

    // Gửi request kèm token, trả nguyên phản hồi để kiểm tra header (ví dụ Location sau khi tạo).
    internal async Task<HttpResponseMessage> SendForResponseAsync(HttpMethod method, string path, string token, object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, cancellationToken);
    }

    internal async Task<(string Token, long Id)> LoginAsync(string phone, string password, string role,
        CancellationToken cancellationToken)
    {
        var result = await ExpectAsync(HttpMethod.Post, "/api/auth/login", HttpStatusCode.OK, null, new { phone, password }, null,
            cancellationToken);
        Require(result.GetProperty("role").GetString() == role, $"Login did not return the expected {role} role.");
        return (result.GetProperty("accessToken").GetString()!, Id(result.GetProperty("user")));
    }
}
