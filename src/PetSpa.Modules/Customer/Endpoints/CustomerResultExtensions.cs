// Định nghĩa cách chuyển kết quả nghiệp vụ khách hàng và thú cưng thành phản hồi HTTP.
// Định nghĩa hoặc hỗ trợ các endpoint CustomerResultExtensions.
using Microsoft.AspNetCore.Http;
using PetSpa.SharedKernel.Application.Abstractions;
using System;
using System.Collections.Generic;
using System.Text;

namespace PetSpa.Modules.Customer.Endpoints
{
    internal static class CustomerResultExtensions
    {
        // Chuyển trạng thái nghiệp vụ và dữ liệu đi kèm thành phản hồi HTTP.
        public static IResult ToHttpResult<T>(
            this Result<T> result,
            string? routeName = null,
            Func<T, object>? routeValues = null)
        {
            return result.Status switch
            {
                ResultStatus.Success => routeName != null && routeValues != null
                    ? Results.CreatedAtRoute(routeName, routeValues(result.Value!), result.Value)
                    : Results.Ok(result.Value),

                ResultStatus.ValidationFailed => Results.UnprocessableEntity(result?.Errors),
                ResultStatus.NotFound => Results.NotFound(result?.Errors),
                ResultStatus.UnActive => Results.BadRequest(result?.Errors),
                ResultStatus.Duplicate => Results.Conflict(result?.Errors),
                _ => Results.BadRequest(result?.Errors)
            };
        }
    }
}
