// Đăng ký các tuyến HTTP và chính sách truy cập cho tùy chọn dịch vụ.
// Định nghĩa hoặc hỗ trợ các endpoint ServiceOptionEndpoints.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Http;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Endpoints;

public static class ServiceOptionEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho tùy chọn dịch vụ.
    public static IEndpointRouteBuilder MapServiceOptionEndpoints(this IEndpointRouteBuilder app)
    {
        // 1. Tạo nhóm endpoint và cấu hình quyền truy cập.
        var group = app.MapGroup("/api/service-options").WithTags("Service Options");
        // 2. Đăng ký các đường dẫn và phương thức HTTP.
        group.MapGet("/", ListAsync).WithName("GetServiceOptions").Produces<CursorPage<ServiceOptionResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapGet("/{id:long}", GetByIdAsync).WithName("GetServiceOptionById").Produces<ServiceOptionResponse>().AllowAnonymous();
        group.MapPost("/", CreateAsync).WithName("CreateServiceOption")
            .Produces<ServiceOptionResponse>(StatusCodes.Status201Created).WithValidation<SaveServiceOptionRequest>()
            .Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        group.MapPut("/{id:long}", UpdateAsync).WithName("UpdateServiceOption")
            .Produces<ServiceOptionResponse>().WithValidation<SaveServiceOptionRequest>()
            .Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        group.MapDelete("/{id:long}", DeleteAsync).WithName("DeleteServiceOption")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        app.MapGet("/api/services/{serviceId:long}/options", ListByServiceAsync)
            .WithTags("Service Options").WithName("GetOptionsByService").Produces<IReadOnlyList<ServiceOptionResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        return app;
    }

    // Đọc danh sách tùy chọn dịch vụ.
    public static async Task<IResult> ListAsync(
        long? serviceId, string? cursor, int? pageSize, ServiceOptionService service, CancellationToken ct,
        bool activeOnly = false, Species? species = null, decimal? weight = null)
    {
        if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
            return ApiProblems.Validation(errors);

        return (await service.ListAsync(serviceId, ct, activeOnly, species, weight, window))
            .ToHttpResult(dtos => Results.Ok(CursorPaging.ToPage(dtos.Select(ToResponse).ToList(), window)));
    }

    // Lấy toàn bộ tùy chọn của một dịch vụ (RES-02); danh sách theo một dịch vụ luôn nhỏ nên không phân trang.
    public static async Task<IResult> ListByServiceAsync(
        long serviceId, ServiceOptionService service, CancellationToken ct,
        bool activeOnly = false, Species? species = null, decimal? weight = null)
        => (await service.ListAsync(serviceId, ct, activeOnly, species, weight))
            .ToHttpResult(dtos => Results.Ok(dtos.Select(ToResponse).ToList()));

    // Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
    public static async Task<IResult> GetByIdAsync(long id, ServiceOptionService service, CancellationToken ct)
        => (await service.GetByIdAsync(id, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Chuyển yêu cầu HTTP đến nghiệp vụ tạo tùy chọn dịch vụ.
    public static async Task<IResult> CreateAsync(
        SaveServiceOptionRequest request, ServiceOptionService service, CancellationToken ct)
        => (await service.CreateAsync(request.ServiceId, request.Species, request.MinWeight, request.MaxWeight,
            request.DurationMinutes, request.UnitPrice, request.Status, ct))
            .ToHttpResult(dto => Results.CreatedAtRoute("GetServiceOptionById", new { id = dto.Id }, ToResponse(dto)));

    // Chuyển yêu cầu HTTP đến nghiệp vụ cập nhật tùy chọn dịch vụ.
    public static async Task<IResult> UpdateAsync(
        long id, SaveServiceOptionRequest request, ServiceOptionService service, CancellationToken ct)
        => (await service.UpdateAsync(id, request.ServiceId, request.Species, request.MinWeight, request.MaxWeight,
            request.DurationMinutes, request.UnitPrice, request.Status, ct))
            .ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Yêu cầu chuyển sang không hoạt động cho tùy chọn dịch vụ.
    public static async Task<IResult> DeleteAsync(long id, ServiceOptionService service, CancellationToken ct)
        => (await service.DeleteAsync(id, ct)).ToHttpResult(_ => Results.NoContent());

    // Chuyển dữ liệu tùy chọn dịch vụ sang cấu trúc phản hồi HTTP.
    private static ServiceOptionResponse ToResponse(ServiceOptionDto dto)
        => new(dto.Id, dto.ServiceId, dto.Species, dto.MinWeight, dto.MaxWeight,
            dto.DurationMinutes, dto.UnitPrice, dto.Status);
}
