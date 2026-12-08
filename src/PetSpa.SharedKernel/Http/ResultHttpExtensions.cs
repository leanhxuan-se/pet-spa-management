// Chuyển kết quả nghiệp vụ Result<T> thành phản hồi HTTP theo một quy ước chung.
using Microsoft.AspNetCore.Http;
using PetSpa.SharedKernel.Application.Abstractions;

namespace PetSpa.SharedKernel.Http;

public static class ResultHttpExtensions
{
    private const string MessageKey = "message";

    // Thành công trả 200 (hoặc onSuccess), tạo mới trả 201 (hoặc onCreated); lỗi trả ProblemDetails.
    public static IResult ToHttpResult<T>(
        this Result<T> result,
        Func<T, IResult>? onSuccess = null,
        Func<T, IResult>? onCreated = null)
        => result.Status switch
        {
            ResultStatus.Success => onSuccess is not null ? onSuccess(result.Value!) : Results.Ok(result.Value),
            ResultStatus.Created => onCreated is not null ? onCreated(result.Value!) : Results.Created((string?)null, result.Value),
            ResultStatus.NoContent => Results.NoContent(),
            _ => result.ToProblem()
        };

    // Tạo ProblemDetails cho một kết quả lỗi, giữ nguyên mã HTTP mà các module đang dùng.
    public static IResult ToProblem<T>(this Result<T> result) => result.Status switch
    {
        ResultStatus.ValidationFailed or ResultStatus.BadRequest
            => FromErrors(result.Errors, StatusCodes.Status400BadRequest, ProblemCodes.ValidationFailed),
        ResultStatus.TimeError => FromErrors(result.Errors, StatusCodes.Status400BadRequest, ProblemCodes.InvalidTimeRange),
        ResultStatus.UnActive => FromErrors(result.Errors, StatusCodes.Status400BadRequest, ProblemCodes.Inactive),
        ResultStatus.Unprocessable => FromErrors(result.Errors, StatusCodes.Status422UnprocessableEntity, ProblemCodes.Unprocessable),
        ResultStatus.Unauthorized => FromErrors(result.Errors, StatusCodes.Status401Unauthorized, ProblemCodes.Unauthorized),
        ResultStatus.Forbidden => FromErrors(result.Errors, StatusCodes.Status403Forbidden, ProblemCodes.Forbidden),
        ResultStatus.NotFound => FromErrors(result.Errors, StatusCodes.Status404NotFound, ProblemCodes.ResourceNotFound),
        ResultStatus.Duplicate => FromErrors(result.Errors, StatusCodes.Status409Conflict, ProblemCodes.Duplicate),
        ResultStatus.Conflict => FromErrors(result.Errors, StatusCodes.Status409Conflict, ProblemCodes.Conflict),
        ResultStatus.ServiceUnavailable => FromErrors(result.Errors, StatusCodes.Status503ServiceUnavailable, ProblemCodes.TemporaryFailure),
        _ => throw new InvalidOperationException($"Result status {result.Status} is not an error.")
    };

    // Chỉ có khóa "message" thì trả ProblemDetails thường; có khóa theo trường thì kèm "errors".
    private static IResult FromErrors(IDictionary<string, string[]>? errors, int statusCode, string code)
    {
        if (errors is null || errors.Count == 0)
            return ApiProblems.Problem(statusCode, code: code);

        if (errors.Count == 1 && errors.TryGetValue(MessageKey, out var messages))
            return ApiProblems.Problem(statusCode, messages.FirstOrDefault(), code);

        return ApiProblems.Validation(errors, statusCode, code);
    }
}
