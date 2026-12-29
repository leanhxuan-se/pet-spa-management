// Đăng ký các tuyến HTTP và chính sách truy cập cho ca làm của nhân viên.
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Endpoints
{
    internal static class StaffShiftEndpoint
    {
        // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho ca làm của nhân viên.
        public static IEndpointRouteBuilder MapStaffShiftEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/staff-shifts").WithTags("StaffShift");

            // Đăng ký các tuyến tra, lập, chỉnh sửa và hủy ca.
            group.MapGet("", GetStaffShiftsAsync).WithName("GetStaffShifts").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin)
                .Produces<PagedStaffShiftResponse>().ProducesValidationProblem();
            group.MapPost("", CreateStaffShiftAsync).WithName("CreateStaffShift").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin)
                .Produces<StaffShiftResponse>(StatusCodes.Status201Created).ProducesValidationProblem()
                .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            // PATCH gộp điều chỉnh lịch ca (quản lý, admin) và vào ca/kết thúc ca (nhân viên của ca, quản lý, admin);
            // route mở cho mọi tài khoản nhân sự, service kiểm tra quyền theo từng nhóm trường.
            group.MapPatch("/{id:long}", UpdateStaffShiftAsync).WithName("UpdateStaffShift").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<StaffShiftResponse>().ProducesValidationProblem()
                .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            group.MapDelete("/{id:long}", CancelStaffShiftAsync).WithName("CancelStaffShift").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin)
                .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

            return app;
        }

        // Đọc danh sách ca làm của nhân viên theo bộ lọc được gửi.
        private static async Task<IResult> GetStaffShiftsAsync(
            [FromQuery] DateOnly? date,
            [FromQuery] long? staffId,
            [FromQuery] string? status,
            [FromQuery] string? cursor,
            [FromQuery] int? pageSize,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.GetPageAsync(date, staffId, status, cursor, pageSize, currentUser, ct)).ToHttpResult();

        // Chuyển yêu cầu HTTP đến nghiệp vụ tạo ca làm của nhân viên.
        private static async Task<IResult> CreateStaffShiftAsync(
            [FromBody] CreateStaffShiftRequest request,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.CreateAsync(request, currentUser, ct)).ToHttpResult();

        // Cập nhật một phần ca làm: lịch ca hoặc trạng thái.
        private static async Task<IResult> UpdateStaffShiftAsync(
            [FromRoute] long id,
            [FromBody] UpdateStaffShiftRequest request,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.PatchAsync(id, request, currentUser, ct)).ToHttpResult();

        // Yêu cầu hủy ca làm của nhân viên theo mã được gửi.
        private static async Task<IResult> CancelStaffShiftAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.CancelAsync(id, currentUser, ct)).ToHttpResult();
    }
}
