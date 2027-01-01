// Đăng ký tuyến gợi ý dịch vụ theo nhu cầu, chỉ dành cho khách hàng đã đăng nhập (D-27).
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class ServiceSuggestionEndpoints
{
    // Tên chính sách giới hạn tần suất, đăng ký ở ResourceModule.
    internal const string RateLimitPolicy = "service-suggestion";

    // Gắn tuyến gợi ý dịch vụ và khai báo quyền truy cập.
    public static IEndpointRouteBuilder MapServiceSuggestionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/services/suggestions", SuggestAsync).WithName("SuggestServices").WithTags("Services")
            .RequireAuthorization(AuthorizationPolicies.CustomerOnly).RequireRateLimiting(RateLimitPolicy)
            .WithValidation<SuggestServicesRequest>().Produces<ServiceSuggestionListResponse>()
            .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status429TooManyRequests).Produces(StatusCodes.Status503ServiceUnavailable);
        return app;
    }

    // Gợi ý dịch vụ theo mô tả, loài và cân nặng.
    private static async Task<IResult> SuggestAsync(
        SuggestServicesRequest request, ServiceSuggestionService service, CancellationToken ct)
        => (await service.SuggestAsync(request, ct))
            .ToHttpResult(items => Results.Ok(new ServiceSuggestionListResponse(items.Select(ToResponse).ToList())));

    // Chuyển gợi ý sang cấu trúc phản hồi HTTP.
    private static ServiceSuggestionResponse ToResponse(ServiceSuggestionDto dto)
        => new(dto.OptionId, dto.ServiceId, dto.ServiceName, dto.Description, dto.MinWeight, dto.MaxWeight,
            dto.DurationMinutes, dto.UnitPrice, dto.Reason);
}
