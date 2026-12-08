// Đăng ký các tuyến HTTP và chính sách truy cập cho dịch vụ.
// Định nghĩa hoặc hỗ trợ các endpoint ServiceEndpoints.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

public static class ServiceEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho dịch vụ.
    public static IEndpointRouteBuilder MapServiceEndpoints(this IEndpointRouteBuilder app)
    {
        // 1. Tạo nhóm endpoint và cấu hình quyền truy cập.
        var group = app.MapGroup("/api/services").WithTags("Services");
        // 2. Đăng ký các đường dẫn và phương thức HTTP.
        group.MapGet("/", ListAsync).WithName("SearchServices").Produces<CursorPage<ServiceResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapGet("/{id:long}", GetByIdAsync).WithName("GetServiceById").Produces<ServiceResponse>().AllowAnonymous();
        group.MapPost("/", CreateAsync).WithName("CreateService")
            .Produces<ServiceResponse>(StatusCodes.Status201Created).WithValidation<SaveServiceRequest>()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).RequireResourceManager();
        group.MapPut("/{id:long}", UpdateAsync).WithName("UpdateService")
            .Produces<ServiceResponse>().WithValidation<SaveServiceRequest>()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).RequireResourceManager();
        group.MapDelete("/{id:long}", DeleteAsync).WithName("DeleteService")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        return app;
    }

    // Đọc danh sách dịch vụ.
    public static async Task<IResult> ListAsync(
        long? categoryId, string? keyword, string? cursor, int? pageSize,
        ServiceCatalogService service, CancellationToken ct, bool activeOnly = false)
    {
        if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
            return ApiProblems.Validation(errors);

        return (await service.ListAsync(categoryId, keyword, ct, activeOnly, window))
            .ToHttpResult(dtos => Results.Ok(CursorPaging.ToPage(dtos.Select(ToResponse).ToList(), window)));
    }

    // Đọc dịch vụ theo mã và trả kết quả tìm thấy.
    public static async Task<IResult> GetByIdAsync(long id, ServiceCatalogService service, CancellationToken ct)
        => (await service.GetByIdAsync(id, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Chuyển yêu cầu HTTP đến nghiệp vụ tạo dịch vụ.
    public static async Task<IResult> CreateAsync(
        SaveServiceRequest request, ServiceCatalogService service, CancellationToken ct)
        => (await service.CreateAsync(request.CategoryId, request.ServiceName, request.Description, request.Status, ct))
            .ToHttpResult(dto => Results.CreatedAtRoute("GetServiceById", new { id = dto.Id }, ToResponse(dto)));

    // Chuyển yêu cầu HTTP đến nghiệp vụ cập nhật dịch vụ.
    public static async Task<IResult> UpdateAsync(
        long id, SaveServiceRequest request, ServiceCatalogService service, CancellationToken ct)
        => (await service.UpdateAsync(id, request.CategoryId, request.ServiceName, request.Description, request.Status, ct))
            .ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Yêu cầu chuyển sang không hoạt động cho dịch vụ.
    public static async Task<IResult> DeleteAsync(long id, ServiceCatalogService service, CancellationToken ct)
        => (await service.DeleteAsync(id, ct)).ToHttpResult(_ => Results.NoContent());

    // Chuyển dữ liệu dịch vụ sang cấu trúc phản hồi HTTP.
    private static ServiceResponse ToResponse(ServiceDto dto)
        => new(dto.Id, dto.CategoryId, dto.ServiceName, dto.Description, dto.Status);
}
