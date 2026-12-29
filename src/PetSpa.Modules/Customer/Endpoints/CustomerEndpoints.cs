// Đăng ký các tuyến HTTP và chính sách truy cập cho khách hàng.
// Định nghĩa hoặc hỗ trợ các endpoint CustomerEndpoints.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using System.Security.Claims;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Customer.Endpoints;

internal static class CustomerEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho khách hàng.
    public static IEndpointRouteBuilder MapCustomerEndpoint(this IEndpointRouteBuilder app)
    {
        // 1. Tạo nhóm endpoint và cấu hình quyền truy cập.
        var group = app.MapGroup("/api/customers").WithTags("Customers"); // gom nhóm các endpoint liên quan đến customer lại ở swagger

        // 2. Đăng ký các đường dẫn và phương thức HTTP.
        group.MapGet("", GetCustomersAsync).WithName("GetCustomers")
            .Produces<CursorPage<CustomerResponse>>().ProducesValidationProblem()
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement);
        group.MapGet("/{id:long}", GetCustomerByIdAsync).WithName("GetCustomerById")
            .Produces<CustomerResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount);
        group.MapPost("/", CreateCustomerAsync).WithName("CreateCustomer")
            .WithValidation<CreateCustomerRequest>(StatusCodes.Status422UnprocessableEntity)
            .Produces<CustomerResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement);
        group.MapPatch("/{id:long}", UpdateCustomerAsync).WithName("UpdateCustomer")
            .WithValidation<UpdateCustomerRequest>(StatusCodes.Status422UnprocessableEntity)
            .Produces<CustomerResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status422UnprocessableEntity)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount);

        return app;
    }

    // Đọc danh sách hồ sơ khách hàng và chuyển kết quả sang phản hồi HTTP.
    public static async Task<IResult> GetCustomersAsync(
        string? keyword,
        string? cursor,
        int? pageSize,
        ICustomerService customerService,
        CancellationToken ct
    )
    {
        if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
            return ApiProblems.Validation(errors);

        return (await customerService.GetAsync(keyword, window, ct)).ToHttpResult();
    }

    // Kiểm tra quyền quản lý hoặc quyền xem hồ sơ của chính mình trước khi đọc khách hàng.
    public static async Task<IResult> GetCustomerByIdAsync(
        long id,
        ClaimsPrincipal currentUser,
        IAuthorizationService authorization,
        ICustomerService customerService,
        CancellationToken ct
    )
    {
        // 1. Kiểm tra quyền truy cập của tài khoản.
        if (currentUser.GetCustomerId() != id &&
            !(await authorization.AuthorizeAsync(currentUser, AuthorizationPolicies.CustomerManagement)).Succeeded)
            return ApiProblems.Forbidden("Bạn chỉ được xem hồ sơ của chính mình.");

        // 2. Lấy thông tin khách hàng.
        var Customer = await customerService.GetByIdAsync(id, ct);

        if (Customer.Status == ResultStatus.NotFound)
        {
            return ApiProblems.NotFound($"Không tìm thấy khách hàng với Id {id}");
        }

        // 3. Trả kết quả xử lý.
        return Customer.ToHttpResult();
    }

    // Tạo khách hàng mới.
    public static async Task<IResult> CreateCustomerAsync(
        CreateCustomerRequest req,
        ICustomerService customerService,
        CancellationToken ct)
    {
        // 1. Gọi dịch vụ xử lý thông tin khách hàng.
        var customer = await customerService.CreateAsync(req, ct);

        // 2. Trả kết quả xử lý.
        return customer.ToHttpResult(onSuccess: created =>
            Results.CreatedAtRoute("GetCustomerById", new { id = created.Id }, created));
    }

    // Kiểm tra quyền quản lý hoặc quyền tự sửa trường được phép rồi cập nhật hồ sơ.
    public static async Task<IResult> UpdateCustomerAsync(
        long id,
        UpdateCustomerRequest req,
        ClaimsPrincipal currentUser,
        IAuthorizationService authorization,
        ICustomerService customerService,
        CancellationToken ct)
    {
        // 1. Kiểm tra quyền truy cập của tài khoản.
        var canManage = (await authorization.AuthorizeAsync(currentUser, AuthorizationPolicies.CustomerManagement)).Succeeded;
        if (!canManage && (currentUser.GetCustomerId() != id || req.HasStatus))
            return ApiProblems.Forbidden("Bạn không có quyền sửa hồ sơ hoặc trạng thái này.");

        // 2. Gọi dịch vụ xử lý thông tin khách hàng.
        var customer = await customerService.UpdateAsync(id, req, ct);

        // 3. Trả kết quả xử lý.
        return customer.ToHttpResult();
    }
}
