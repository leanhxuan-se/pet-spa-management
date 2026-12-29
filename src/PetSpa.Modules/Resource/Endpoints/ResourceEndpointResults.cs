// Gắn chính sách quản lý danh mục và mã lỗi quyền cho các tuyến ghi của Resource.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class ResourceEndpointResults
{
    // Gắn chính sách yêu cầu quyền quản lý danh mục vào tuyến.
    public static RouteHandlerBuilder RequireResourceManager(this RouteHandlerBuilder builder)
        => builder.RequireAuthorization(AuthorizationPolicies.Manager)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);
}
