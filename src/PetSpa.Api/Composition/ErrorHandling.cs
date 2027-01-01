// Chuẩn hóa mọi phản hồi lỗi của API thành ProblemDetails có "code" và "traceId".

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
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
            problem.Detail ??= DefaultDetail(status);
            // Mã của request để đối chiếu lỗi phía client với log server.
            problem.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
        });
        services.AddExceptionHandler<UnhandledExceptionHandler>();
        // Ném lỗi binding ở mọi môi trường để bộ xử lý bên dưới trả tên trường sai thay vì 400 rỗng.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        return services;
    }

    // Bắt ngoại lệ chưa xử lý và gắn ProblemDetails cho các mã lỗi không có nội dung (401, 403, 429...).
    public static WebApplication UsePetSpaErrorHandling(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    // Thông điệp cho lỗi do middleware trả ra (xác thực, phân quyền, giới hạn tần suất), vốn không có nội dung.
    private static string? DefaultDetail(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => "Bạn chưa đăng nhập hoặc phiên đăng nhập đã hết hạn.",
        StatusCodes.Status403Forbidden => "Bạn không có quyền thực hiện thao tác này.",
        StatusCodes.Status404NotFound => "Không tìm thấy nội dung được yêu cầu.",
        StatusCodes.Status429TooManyRequests => "Bạn đã thử quá nhiều lần. Vui lòng chờ một phút rồi thử lại.",
        _ => null
    };

    // Lỗi kết nối, timeout hoặc lỗi PostgreSQL thuộc loại tạm thời (hết tài nguyên, deadlock...) mới được xem là tạm thời.
    // PostgresException là lớp con của NpgsqlException: lỗi ràng buộc dữ liệu không được báo 503.
    internal static bool IsDatabaseUnavailable(Exception exception) =>
        FindNpgsqlException(exception) is { } npgsql && (npgsql is not PostgresException || npgsql.IsTransient);

    // Lỗi vi phạm ràng buộc dữ liệu chưa được module bắt riêng: trả 409 hoặc 400 thay vì 503/500.
    internal static (int Status, string Code, string Detail)? ClassifyConstraintViolation(Exception exception) =>
        FindNpgsqlException(exception) is PostgresException postgres
            ? postgres.SqlState switch
            {
                PostgresErrorCodes.UniqueViolation => (StatusCodes.Status409Conflict, ProblemCodes.Duplicate,
                    "Dữ liệu bị trùng với một bản ghi đã có."),
                PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation => (StatusCodes.Status409Conflict,
                    ProblemCodes.Conflict, "Dữ liệu tham chiếu không tồn tại hoặc đang được sử dụng."),
                PostgresErrorCodes.NotNullViolation or PostgresErrorCodes.CheckViolation
                    or PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange
                    or PostgresErrorCodes.CharacterNotInRepertoire // Chuỗi chứa ký tự NUL, PostgreSQL không lưu được.
                    => (StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed,
                        "Dữ liệu thiếu, sai giá trị hoặc vượt độ dài cho phép."),
                _ => null
            }
            : null;

    private static NpgsqlException? FindNpgsqlException(Exception exception) => exception switch
    {
        NpgsqlException npgsql => npgsql,
        DbUpdateException or InvalidOperationException => exception.InnerException as NpgsqlException,
        _ => null
    };
}

// Trả 503 khi database tạm không khả dụng, 409/400 cho lỗi ràng buộc dữ liệu, 500 cho lỗi khác; không lộ stack trace, SQL hay secret.
internal sealed partial class UnhandledExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (context.Response.HasStarted)
            return false;

        if (exception is BadHttpRequestException badRequest)
            return await WriteBadRequestAsync(context, badRequest);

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
        else if (ErrorHandling.ClassifyConstraintViolation(exception) is { } violation)
        {
            // Lỗi phía dữ liệu gửi lên, không phải sự cố hệ thống: không lộ tên ràng buộc hay SQL.
            logger.LogWarning(exception, "Database constraint violation while handling {Method} {Path}.",
                context.Request.Method, context.Request.Path);
            (status, code, detail) = violation;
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

    // Body JSON sai cú pháp, sai kiểu, thiếu trường bắt buộc hoặc có trường ngoài hợp đồng.
    private async ValueTask<bool> WriteBadRequestAsync(HttpContext context, BadHttpRequestException exception)
    {
        var errors = new Dictionary<string, string[]>();
        if (exception.InnerException is JsonException json)
        {
            var unmapped = UnmappedProperty().Match(json.Message);
            if (unmapped.Success)
                errors[unmapped.Groups[1].Value] = ["Trường này không thuộc hợp đồng API."];
            else
                errors[FieldName(json.Path)] = ["Giá trị không đúng định dạng hoặc kiểu dữ liệu."];
        }

        context.Response.StatusCode = exception.StatusCode;
        var problem = errors.Count > 0
            ? new HttpValidationProblemDetails(errors)
            : new ProblemDetails();
        problem.Status = exception.StatusCode;
        problem.Detail = errors.Count > 0 ? errors.Values.First()[0] : "Yêu cầu không đúng định dạng.";
        problem.Extensions["code"] = ProblemCodes.ValidationFailed;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    // "$.pet.weight" -> "pet.weight"; thiếu đường dẫn thì dùng "body".
    private static string FieldName(string? path)
        => string.IsNullOrEmpty(path) || path == "$" ? "body" : path.TrimStart('$', '.');

    [GeneratedRegex("The JSON property '([^']+)' could not be mapped")]
    private static partial Regex UnmappedProperty();
}
