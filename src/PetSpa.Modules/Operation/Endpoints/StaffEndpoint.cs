// Đăng ký các tuyến HTTP và chính sách truy cập cho nhân viên.
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Operation.Application.Services;
using System.Security.Claims;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;


namespace PetSpa.Modules.Operation.Endpoints
{
    internal static class StaffEndpoint
    {
        // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho nhân viên.
        public static IEndpointRouteBuilder MapStaffEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/staff").WithTags("Staff"); // gom nhóm các endpoint liên quan đến staff lại ở swagger

            // Đăng ký tra nhân viên rảnh và bận theo quyền vận hành.
            group.MapGet("/available", GetAvailableStaffAsync).WithName("GetAvailableStaffs").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<List<StaffResponse>>();
            group.MapGet("/unavailable", GetUnAvailableStaffAsync).WithName("GetUnavailableStaffs").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<List<StaffResponse>>();
            // Giới hạn nhóm tuyến quản trị hồ sơ cho vai trò được phép.
            var management = group.MapGroup("").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin);
            management.MapGet("", GetStaffsAsync).WithName("GetStaffs")
                .Produces<CursorPage<StaffResponse>>().ProducesValidationProblem();
            management.MapGet("/{id:long}", GetStaffByIdAsync).WithName("GetStaffById")
                .Produces<StaffResponse>().Produces(StatusCodes.Status404NotFound);
            management.MapPost("", CreateStaffAsync).WithName("CreateStaff")
                .WithValidation<CreateStaffRequest>()
                .Produces<StaffResponse>(StatusCodes.Status201Created).Produces(StatusCodes.Status409Conflict);
            management.MapPatch("/{id:long}", UpdateStaffAsync).WithName("UpdateStaff")
                .WithValidation<UpdateStaffRequest>()
                .Produces<StaffResponse>().Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            management.MapDelete("/{id:long}", DeleteStaffAsync).WithName("DeactivateStaff")
                .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

            return app;
        }
        // Đọc danh sách hồ sơ nhân viên theo quyền quản lý.
        public async static Task<IResult> GetStaffsAsync(
            string? cursor,
            int? pageSize,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        {
            if (!CursorPaging.TryReadWindow(cursor, pageSize, out var window, out var errors))
                return ApiProblems.Validation(errors);

            return (await service.GetStaffsAsync(window, currentUser, ct)).ToHttpResult();
        }

        // Đọc hồ sơ nhân viên theo mã.
        public async static Task<IResult> GetStaffByIdAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.GetStaffByIdAsync(id, currentUser, ct)).ToHttpResult();

        // Chuyển yêu cầu HTTP đến nghiệp vụ tạo nhân viên.
        public async static Task<IResult> CreateStaffAsync(
            [FromBody] CreateStaffRequest request,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.CreateStaffAsync(request, currentUser, ct)).ToHttpResult();

        // Cập nhật một phần hồ sơ nhân viên; trường không gửi giữ nguyên.
        public async static Task<IResult> UpdateStaffAsync(
            [FromRoute] long id,
            [FromBody] UpdateStaffRequest request,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.UpdateStaffAsync(id, request, currentUser, ct)).ToHttpResult();

        // Yêu cầu chuyển sang không hoạt động cho nhân viên.
        public async static Task<IResult> DeleteStaffAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.DeleteStaffAsync(id, currentUser, ct)).ToHttpResult();

        // Tra nhân viên có thể nhận việc theo khung giờ yêu cầu.
        public async static Task<IResult> GetAvailableStaffAsync(
            [FromQuery] DateTime? startTime,
            [FromQuery] DateTime? endTime,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.GetAvailabilityAsync(startTime, endTime, true, currentUser, ct)).ToHttpResult();
        // Tra nhân viên đang bận theo khung giờ yêu cầu.
        public async static Task<IResult> GetUnAvailableStaffAsync(
            [FromQuery] DateTime? startTime,
            [FromQuery] DateTime? endTime,
            ClaimsPrincipal currentUser,
            StaffService service,
            CancellationToken ct)
        => (await service.GetAvailabilityAsync(startTime, endTime, false, currentUser, ct)).ToHttpResult();
    }
}
