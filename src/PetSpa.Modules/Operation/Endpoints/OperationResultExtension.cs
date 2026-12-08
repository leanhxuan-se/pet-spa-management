// Định nghĩa cách chuyển kết quả nghiệp vụ vận hành thành phản hồi HTTP.
using Microsoft.AspNetCore.Http;
using PetSpa.SharedKernel.Application.Abstractions;

namespace PetSpa.Modules.Operation.Endpoints
{
    internal static class OperationResultExtensions
    {
        // Chuyển trạng thái nghiệp vụ và dữ liệu đi kèm thành phản hồi HTTP.
        public static IResult ToHttpResult<T>(
            this Result<T> result,
            string? routeName = null,
            Func<T, object>? routeValues = null)
        {
            return result.Status switch
            {
                ResultStatus.Success => Results.Ok(result.Value),
                ResultStatus.Created => routeName is not null && routeValues is not null && result.Value is not null
                    ? Results.CreatedAtRoute(routeName, routeValues(result.Value), result.Value)
                    : Results.Created((string?)null, result.Value),
                ResultStatus.NoContent => Results.NoContent(),
                ResultStatus.ValidationFailed => Results.ValidationProblem(result.Errors ?? new Dictionary<string, string[]>()),
                ResultStatus.NotFound => Results.NotFound(result.Errors),
                ResultStatus.Unauthorized => result.Errors is not null
                    ? Results.Json(result.Errors, statusCode: StatusCodes.Status401Unauthorized)
                    : Results.Unauthorized(),
                ResultStatus.Forbidden => Results.Json(result.Errors, statusCode: StatusCodes.Status403Forbidden),
                ResultStatus.Conflict => Results.Conflict(result.Errors),
                ResultStatus.Duplicate => Results.Conflict(result.Errors),
                ResultStatus.UnActive => Results.BadRequest(result.Errors),
                ResultStatus.TimeError => Results.BadRequest(result.Errors),
                ResultStatus.BadRequest => Results.BadRequest(result.Errors),
                _ => Results.BadRequest(result.Errors)
            };
        }
    }
}
