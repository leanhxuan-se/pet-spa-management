// GET có điều kiện cho các tuyến client hỏi lại định kỳ (BR-OPS-14): ETag theo nội dung và 304 khi không đổi.
// Server vẫn chạy truy vấn, nhưng không gửi lại body khi client đã có bản mới nhất, nên giảm tải mạng và việc vẽ lại màn hình WPF.
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace PetSpa.SharedKernel.Http;

public static class ConditionalGet
{
    // Gắn ETag cho phản hồi 200 có body và trả 304 khi If-None-Match khớp.
    public static RouteHandlerBuilder WithETag(this RouteHandlerBuilder builder)
        => builder
            .AddEndpointFilter<ETagFilter>()
            .Produces(StatusCodes.Status304NotModified);
}

internal sealed class ETagFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var result = await next(context);
        if (result is not (IStatusCodeHttpResult { StatusCode: StatusCodes.Status200OK } and IValueHttpResult { Value: { } value }))
            return result;

        var http = context.HttpContext;
        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var tag = ComputeTag(JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), json));

        // Dữ liệu riêng theo người dùng: chỉ client được cache và phải hỏi lại server mỗi lần dùng.
        var headers = http.Response.Headers;
        headers.ETag = tag;
        headers.CacheControl = "private, no-cache";
        headers.Vary = HeaderNames.Authorization;

        return Matches(http.Request.Headers.IfNoneMatch, tag)
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : result;
    }

    // ETag yếu vì body có thể khác byte (nén, thứ tự header) nhưng cùng nghĩa.
    internal static string ComputeTag(byte[] body)
        => $"W/\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"";

    // So khớp yếu theo RFC 9110: bỏ tiền tố W/ ở cả hai phía; "*" khớp mọi giá trị.
    internal static bool Matches(Microsoft.Extensions.Primitives.StringValues ifNoneMatch, string tag)
    {
        var opaque = Opaque(tag);
        foreach (var header in ifNoneMatch)
        {
            foreach (var candidate in (header ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                if (candidate == "*" || Opaque(candidate) == opaque)
                    return true;
            }
        }
        return false;
    }

    private static string Opaque(string tag) => tag.StartsWith("W/", StringComparison.Ordinal) ? tag[2..] : tag;
}
