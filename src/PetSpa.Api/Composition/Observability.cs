// Log có cấu trúc: mỗi request có correlation id nằm trong scope log và trong header phản hồi.
// Chỉ ghi phương thức, đường dẫn, mã trạng thái và thời gian; không ghi body, query string hay header (BR-GEN-08).
using System.Diagnostics;
using Microsoft.AspNetCore.HttpLogging;

namespace PetSpa.Api.Composition;

internal static class Observability
{
    public const string CorrelationHeader = "X-Correlation-ID";
    private const int MaxCorrelationLength = 64;

    public static WebApplicationBuilder AddPetSpaObservability(this WebApplicationBuilder builder)
    {
        // Ngoài Development, ghi log dạng JSON kèm scope để công cụ thu log tách được trường CorrelationId.
        if (!builder.Environment.IsDevelopment())
        {
            builder.Logging.ClearProviders();
            builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
        }

        // Bật log request dù cấu hình chung đặt Microsoft.AspNetCore ở mức Warning.
        builder.Logging.AddFilter("Microsoft.AspNetCore.HttpLogging", LogLevel.Information);
        builder.Services.AddHttpLogging(options =>
        {
            options.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath |
                HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
            options.CombineLogs = true;
        });
        return builder;
    }

    // Đặt correlation id trước mọi middleware khác để log lỗi cũng mang id này.
    public static WebApplication UsePetSpaObservability(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("PetSpa.Request");
        app.Use(async (context, next) =>
        {
            var correlationId = ReadCorrelationId(context);
            context.TraceIdentifier = correlationId;
            context.Response.Headers[CorrelationHeader] = correlationId;
            using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
                await next(context);
        });
        app.UseHttpLogging();
        return app;
    }

    // Nhận id do client gửi nếu hợp lệ (để nối log WPF và server), nếu không dùng trace id của request.
    private static string ReadCorrelationId(HttpContext context)
    {
        var supplied = context.Request.Headers[CorrelationHeader].ToString();
        if (supplied.Length is > 0 and <= MaxCorrelationLength &&
            supplied.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
            return supplied;

        return Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
    }
}
