// Đăng ký các tuyến HTTP và chính sách truy cập cho dịch vụ.
// Tạo và liệt kê dịch vụ lồng dưới danh mục; tìm kiếm và thao tác trực tiếp qua đường dẫn phẳng /api/services.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class ServiceEndpoints
{
    private const string ServiceById = "GetServiceById";

    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho dịch vụ.
    public static IEndpointRouteBuilder MapServiceEndpoints(this IEndpointRouteBuilder app)
    {
        // Dịch vụ của một danh mục.
        var byCategory = app.MapGroup("/api/categories/{categoryId:long}/services").WithTags("Services");
        byCategory.MapGet("/", ListByCategoryAsync).WithName("GetCategoryServices").Produces<CursorPage<ServiceResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        byCategory.MapPost("/", CreateAsync).WithName("CreateService")
            .Produces<ServiceResponse>(StatusCodes.Status201Created).WithValidation<CreateServiceRequest>()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).RequireResourceManager();

        // Tìm kiếm và thao tác trực tiếp theo mã dịch vụ.
        var group = app.MapGroup("/api/services").WithTags("Services");
        group.MapGet("/", SearchAsync).WithName("SearchServices").Produces<CursorPage<ServiceResponse>>()
            .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapGet("/{id:long}", GetByIdAsync).WithName(ServiceById).Produces<ServiceResponse>()
            .Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapPatch("/{id:long}", UpdateAsync).WithName("UpdateService")
            .Produces<ServiceResponse>().WithValidation<UpdateServiceRequest>()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).RequireResourceManager();
        group.MapDelete("/{id:long}", DeleteAsync).WithName("DeleteService")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        return app;
    }

    // Liệt kê dịch vụ của danh mục ở đường dẫn.
    public static Task<IResult> ListByCategoryAsync(
        long categoryId, string? keyword, string? cursor, int? pageSize,
        ServiceCatalogService service, CancellationToken ct, bool activeOnly = false)
        => SearchAsync(categoryId, keyword, cursor, pageSize, service, ct, activeOnly);

    // Tìm dịch vụ theo danh mục và từ khóa.
    public static async Task<IResult> SearchAsync(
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

    // Tạo dịch vụ trong danh mục ở đường dẫn.
    public static async Task<IResult> CreateAsync(
        long categoryId, CreateServiceRequest request, ServiceCatalogService service, CancellationToken ct)
        => (await service.CreateAsync(categoryId, request, ct))
            .ToHttpResult(dto => Results.CreatedAtRoute(ServiceById, new { id = dto.Id }, ToResponse(dto)));

    // Cập nhật một phần dịch vụ.
    public static async Task<IResult> UpdateAsync(
        long id, UpdateServiceRequest request, ServiceCatalogService service, CancellationToken ct)
        => (await service.UpdateAsync(id, request, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Yêu cầu chuyển sang không hoạt động cho dịch vụ.
    public static async Task<IResult> DeleteAsync(long id, ServiceCatalogService service, CancellationToken ct)
        => (await service.DeleteAsync(id, ct)).ToHttpResult(_ => Results.NoContent());

    // Chuyển dữ liệu dịch vụ sang cấu trúc phản hồi HTTP.
    private static ServiceResponse ToResponse(ServiceDto dto)
        => new(dto.Id, dto.CategoryId, dto.ServiceName, dto.Description, dto.Status);
}
