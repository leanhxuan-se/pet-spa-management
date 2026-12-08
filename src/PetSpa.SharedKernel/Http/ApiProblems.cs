// Tạo phản hồi lỗi chuẩn ProblemDetails (RFC 9457) dùng chung cho mọi module.
using Microsoft.AspNetCore.Http;

namespace PetSpa.SharedKernel.Http;

// Mã lỗi ổn định trong trường "code" để client nhận diện lỗi mà không phải đọc thông điệp.
public static class ProblemCodes
{
    public const string ValidationFailed = "ValidationFailed";
    public const string InvalidTimeRange = "InvalidTimeRange";
    public const string Inactive = "Inactive";
    public const string Unauthorized = "Unauthorized";
    public const string Forbidden = "Forbidden";
    public const string ResourceNotFound = "ResourceNotFound";
    public const string Conflict = "Conflict";
    public const string Duplicate = "Duplicate";
    public const string Unprocessable = "Unprocessable";
    public const string RateLimited = "RateLimited";
    public const string TemporaryFailure = "TemporaryFailure";
    public const string InternalError = "InternalError";

    // Chọn mã mặc định theo mã HTTP khi nơi tạo lỗi không chỉ định.
    public static string ForStatus(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => ValidationFailed,
        StatusCodes.Status401Unauthorized => Unauthorized,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => ResourceNotFound,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status422UnprocessableEntity => Unprocessable,
        StatusCodes.Status429TooManyRequests => RateLimited,
        StatusCodes.Status503ServiceUnavailable => TemporaryFailure,
        >= 500 => InternalError,
        _ => ValidationFailed
    };
}

public static class ApiProblems
{
    internal const string CodeKey = "code";

    // Lỗi theo từng trường (400 mặc định, 422 khi vi phạm quy tắc nghiệp vụ).
    public static IResult Validation(
        IDictionary<string, string[]> errors,
        int statusCode = StatusCodes.Status400BadRequest,
        string? code = null,
        string? detail = null)
        => Results.ValidationProblem(
            errors,
            detail: detail ?? FirstMessage(errors),
            extensions: Extensions(code ?? ProblemCodes.ForStatus(statusCode)),
            statusCode: statusCode);

    // Lỗi chỉ có một thông điệp, không gắn với trường cụ thể.
    public static IResult Problem(int statusCode, string? detail = null, string? code = null)
        => Results.Problem(
            detail: detail,
            statusCode: statusCode,
            extensions: Extensions(code ?? ProblemCodes.ForStatus(statusCode)));

    public static IResult NotFound(string? detail = null) => Problem(StatusCodes.Status404NotFound, detail);
    public static IResult Conflict(string? detail = null, string? code = null) => Problem(StatusCodes.Status409Conflict, detail, code);
    public static IResult Forbidden(string? detail = null) => Problem(StatusCodes.Status403Forbidden, detail);
    public static IResult Unauthorized(string? detail = null) => Problem(StatusCodes.Status401Unauthorized, detail);
    public static IResult Unavailable(string? detail = null) => Problem(StatusCodes.Status503ServiceUnavailable, detail);

    // Lấy thông điệp đầu tiên để làm "detail" cho người đọc.
    internal static string? FirstMessage(IDictionary<string, string[]>? errors)
        => errors?.Values.SelectMany(messages => messages).FirstOrDefault();

    private static Dictionary<string, object?> Extensions(string code) => new() { [CodeKey] = code };
}
