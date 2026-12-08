// Định nghĩa cách chuyển kết quả danh mục thành phản hồi HTTP và gắn chính sách quản lý.
// Định nghĩa hoặc hỗ trợ các endpoint ResourceEndpointResults.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class ResourceEndpointResults
{
    // Chuyển trạng thái nghiệp vụ và dữ liệu đi kèm thành phản hồi HTTP.
    public static IResult ToHttpResult<T>(this ResourceResult<T> result, Func<T, IResult> onSuccess)
        => result.Status switch
        {
            ResourceResultStatus.Success => onSuccess(result.Value!),
            ResourceResultStatus.NotFound => ApiProblems.NotFound(result.Message),
            ResourceResultStatus.ValidationFailed => ApiProblems.Validation(result.Errors!),
            ResourceResultStatus.Conflict => ApiProblems.Conflict(result.Message),
            _ => throw new InvalidOperationException("Unsupported resource result.")
        };

    // Gắn chính sách yêu cầu quyền quản lý danh mục vào tuyến.
    public static RouteHandlerBuilder RequireResourceManager(this RouteHandlerBuilder builder)
        => builder.RequireAuthorization(AuthorizationPolicies.ResourceManager)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);
}
