// Chuẩn hóa mọi phản hồi lỗi của API thành ProblemDetails có "code" và "traceId".
using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Api.Composition;

internal static class ErrorHandling
{
    // Đăng ký dịch vụ ProblemDetails và bộ xử lý ngoại lệ toàn cục.
    public static IServiceCollection AddPetSpaErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;
            problem.Extensions.TryAdd("code", ProblemCodes.ForStatus(status));
            problem.Extensions.TryAdd("traceId",
                Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
        });
        services.AddExceptionHandler<UnhandledExceptionHandler>();
        return services;
    }

    // Bắt ngoại lệ chưa xử lý và gắn ProblemDetails cho các mã lỗi không có nội dung (401, 403, 429...).
    public static WebApplication UsePetSpaErrorHandling(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    // Lỗi kết nối hoặc timeout PostgreSQL được xem là tạm thời.
    internal static bool IsDatabaseUnavailable(Exception exception) =>
        exception is NpgsqlException ||
        (exception is DbUpdateException or InvalidOperationException && exception.InnerException is NpgsqlException);
}

// Trả 503 khi database tạm không khả dụng, 500 cho lỗi khác; không lộ stack trace, SQL hay secret.
internal sealed class UnhandledExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (context.Response.HasStarted)
            return false;

        int status;
        string code;
        string detail;
        if (ErrorHandling.IsDatabaseUnavailable(exception))
        {
            logger.LogWarning(exception, "Database unavailable while handling {Method} {Path}.",
                context.Request.Method, context.Request.Path);
            (status, code, detail) = (StatusCodes.Status503ServiceUnavailable, ProblemCodes.TemporaryFailure,
                "Hệ thống tạm thời không ghi được dữ liệu. Vui lòng thử lại.");
        }
        else if (exception is BadHttpRequestException badRequest)
        {
            // Body JSON sai định dạng hoặc thiếu tham số bắt buộc.
            (status, code, detail) = (badRequest.StatusCode, ProblemCodes.ValidationFailed,
                "Yêu cầu không đúng định dạng.");
        }
        else
        {
            logger.LogError(exception, "Unhandled exception while handling {Method} {Path}.",
                context.Request.Method, context.Request.Path);
            (status, code, detail) = (StatusCodes.Status500InternalServerError, ProblemCodes.InternalError,
                "Đã xảy ra lỗi ngoài dự kiến.");
        }

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails =
            {
                Status = status,
                Detail = detail,
                Extensions = { ["code"] = code }
            }
        });
    }
}
