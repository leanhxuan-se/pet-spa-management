// Đăng ký các tuyến HTTP và chính sách truy cập cho danh mục dịch vụ.
// Định nghĩa hoặc hỗ trợ các endpoint CategoryEndpoints.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Application.Services;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Endpoints.Responses;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Endpoints;

internal static class CategoryEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho danh mục dịch vụ.
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        // 1. Tạo nhóm endpoint và cấu hình quyền truy cập.
        var group = app.MapGroup("/api/categories").WithTags("Categories");
        // 2. Đăng ký các đường dẫn và phương thức HTTP.
        group.MapGet("/", ListAsync).WithName("GetCategories").Produces<CursorPage<CategoryResponse>>()
            .ProducesValidationProblem().AllowAnonymous();
        group.MapGet("/{id:long}", GetByIdAsync).WithName("GetCategoryById").Produces<CategoryResponse>()
            .Produces(StatusCodes.Status404NotFound).AllowAnonymous();
        group.MapPost("/", CreateAsync).WithName("CreateCategory")
            .Produces<CategoryResponse>(StatusCodes.Status201Created).WithValidation<CreateCategoryRequest>()
            .Produces(StatusCodes.Status409Conflict).RequireResourceManager();
        group.MapPatch("/{id:long}", UpdateAsync).WithName("UpdateCategory")
            .Produces<CategoryResponse>().WithValidation<UpdateCategoryRequest>()
            .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).RequireResourceManager();
        group.MapDelete("/{id:long}", DeleteAsync).WithName("DeleteCategory")
            .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).RequireResourceManager();
        return app;
    }

    // Đọc danh sách danh mục dịch vụ.
    public static async Task<IResult> ListAsync(string? cursor, int? pageSize, CategoryService service, CancellationToken ct)
    {
        if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
            return ApiProblems.Validation(errors);

        var categories = (await service.ListAsync(ct, window)).Select(ToResponse).ToList();
        return Results.Ok(CursorPaging.ToPage(categories, window));
    }

    // Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
    public static async Task<IResult> GetByIdAsync(long id, CategoryService service, CancellationToken ct)
        => (await service.GetByIdAsync(id, ct)).ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Chuyển yêu cầu HTTP đến nghiệp vụ tạo danh mục dịch vụ.
    public static async Task<IResult> CreateAsync(
        CreateCategoryRequest request, CategoryService service, CancellationToken ct)
        => (await service.CreateAsync(request.Name, request.Description, request.Status, ct))
            .ToHttpResult(dto => Results.CreatedAtRoute("GetCategoryById", new { id = dto.Id }, ToResponse(dto)));

    // Chuyển yêu cầu cập nhật một phần danh mục dịch vụ đến nghiệp vụ.
    public static async Task<IResult> UpdateAsync(
        long id, UpdateCategoryRequest request, CategoryService service, CancellationToken ct)
        => (await service.UpdateAsync(id, request, ct))
            .ToHttpResult(dto => Results.Ok(ToResponse(dto)));

    // Yêu cầu chuyển sang không hoạt động cho danh mục dịch vụ.
    public static async Task<IResult> DeleteAsync(long id, CategoryService service, CancellationToken ct)
        => (await service.DeleteAsync(id, ct)).ToHttpResult(_ => Results.NoContent());

    // Chuyển dữ liệu danh mục dịch vụ sang cấu trúc phản hồi HTTP.
    private static CategoryResponse ToResponse(CategoryDto dto)
        => new(dto.Id, dto.Name, dto.Description, dto.Status);
}
