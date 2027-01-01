// Đăng ký các tuyến HTTP và chính sách truy cập cho tùy chọn dịch vụ, lồng dưới dịch vụ.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class ServiceOptionEndpoints
{
    private const string OptionById = "GetServiceOptionById";

    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho tùy chọn dịch vụ.
    public static IEndpointRouteBuilder MapServiceOptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/services/{serviceId:long}/options").WithTags("Service Options");
        // Danh sách theo một dịch vụ luôn nhỏ nên trả mảng, không phân trang (RES-02).
        group.MapGet("/", ListAsync).WithName("GetOptionsByService").Produces<IReadOnlyList<ServiceOptionResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapGet("/{optionId:long}", GetByIdAsync).WithName(OptionById).Produces<ServiceOptionResponse>()
            .Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapPost("/", CreateAsync).WithName("CreateServiceOption")
            .Produces<ServiceOptionResponse>(StatusCodes.Status201Created).WithValidation<CreateServiceOptionRequest>()
            .Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        group.MapPatch("/{optionId:long}", UpdateAsync).WithName("UpdateServiceOption")
            .Produces<ServiceOptionResponse>().WithValidation<UpdateServiceOptionRequest>()
            .Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        group.MapDelete("/{optionId:long}", DeleteAsync).WithName("DeleteServiceOption")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        return app;
    }

    // Lấy tùy chọn của dịch vụ, lọc theo trạng thái, loài và cân nặng.
    public static async Task<IResult> ListAsync(
        long serviceId, ServiceOptionService service, CancellationToken ct,
        bool activeOnly = false, Species? species = null, decimal? weight = null)
        => (await service.ListAsync(serviceId, ct, activeOnly, species, weight))
            .ToHttpResult(dtos => Results.Ok(dtos.Select(ToResponse).ToList()));

    // Đọc một tùy chọn của dịch vụ.
    public static async Task<IResult> GetByIdAsync(
        long serviceId, long optionId, ServiceOptionService service, CancellationToken ct)
        => (await service.GetByIdAsync(serviceId, optionId, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Tạo tùy chọn cho dịch vụ ở đường dẫn.
    public static async Task<IResult> CreateAsync(
        long serviceId, CreateServiceOptionRequest request, ServiceOptionService service, CancellationToken ct)
        => (await service.CreateAsync(serviceId, request, ct))
            .ToHttpResult(dto => Results.CreatedAtRoute(OptionById, new { serviceId, optionId = dto.Id }, ToResponse(dto)));

    // Cập nhật một phần tùy chọn của dịch vụ.
    public static async Task<IResult> UpdateAsync(
        long serviceId, long optionId, UpdateServiceOptionRequest request, ServiceOptionService service, CancellationToken ct)
        => (await service.UpdateAsync(serviceId, optionId, request, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Chuyển tùy chọn sang không hoạt động.
    public static async Task<IResult> DeleteAsync(
        long serviceId, long optionId, ServiceOptionService service, CancellationToken ct)
        => (await service.DeleteAsync(serviceId, optionId, ct)).ToHttpResult(_ => Results.NoContent());

    // Chuyển dữ liệu tùy chọn dịch vụ sang cấu trúc phản hồi HTTP.
    private static ServiceOptionResponse ToResponse(ServiceOptionDto dto)
        => new(dto.Id, dto.ServiceId, dto.Species, dto.MinWeight, dto.MaxWeight,
            dto.DurationMinutes, dto.UnitPrice, dto.Status);
}
