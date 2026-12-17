// Ghi một dòng log cho mỗi request: phương thức, đường dẫn, mã trạng thái và thời gian xử lý.
// Không ghi body, query string hay header để không lộ mật khẩu, token hay số điện thoại (BR-GEN-08).
using System.Diagnostics;

namespace PetSpa.Api.Composition;

internal static class RequestLogging
{
    public static WebApplication UseRequestLogging(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("PetSpa.Request");
        app.Use(async (context, next) =>
        {
            var stopwatch = Stopwatch.StartNew();
            await next(context);
            logger.LogInformation("{Method} {Path} -> {StatusCode} ({ElapsedMs} ms)",
                context.Request.Method, context.Request.Path, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);
        });
        return app;
    }
}
