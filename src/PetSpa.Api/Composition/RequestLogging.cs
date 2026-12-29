// Ghi một dòng log cho mỗi request: phương thức, đường dẫn, mã trạng thái và thời gian xử lý.
// Không ghi body, query string hay header để không lộ mật khẩu, token hay số điện thoại (BR-GEN-08).
using System.Diagnostics;

namespace PetSpa.Api.Composition;

internal static class RequestLogging
{
    // Log "Request starting/finished" có sẵn của ASP.NET Core ghi cả query string nên phải tắt. Đặt mức log ở đây vì
    // gói publish không có appsettings.json, và App Service trên Linux đổi dấu chấm trong tên App setting thành "_".
    public static WebApplicationBuilder AddRequestLogging(this WebApplicationBuilder builder)
    {
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        return builder;
    }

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
