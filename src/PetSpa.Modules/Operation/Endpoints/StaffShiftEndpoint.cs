// Đăng ký các tuyến HTTP và chính sách truy cập cho ca làm của nhân viên.
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Endpoints.Requests;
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
            group.MapGet("", GetStaffShiftsAsync).WithName("GetStaffShifts").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin);
            group.MapPost("", CreateStaffShiftAsync).WithName("CreateStaffShift").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin);
            group.MapPut("/{id:long}", UpdateStaffShiftAsync).WithName("UpdateStaffShift").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin);
            group.MapDelete("/{id:long}", CancelStaffShiftAsync).WithName("CancelStaffShift").RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin);
            // Đăng ký các tuyến ghi nhận vào ca và kết thúc ca.
            group.MapPost("/{id:long}/start", StartStaffShiftAsync).WithName("StartStaffShift").RequireAuthorization(AuthorizationPolicies.StaffOnly);
            group.MapPost("/{id:long}/finish", FinishStaffShiftAsync).WithName("FinishStaffShift").RequireAuthorization(AuthorizationPolicies.StaffOnly);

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

        // Chuyển yêu cầu HTTP đến nghiệp vụ cập nhật ca làm của nhân viên.
        private static async Task<IResult> UpdateStaffShiftAsync(
            [FromRoute] long id,
            [FromBody] UpdateStaffShiftRequest request,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.UpdateAsync(id, request, currentUser, ct)).ToHttpResult();

        // Yêu cầu hủy ca làm của nhân viên theo mã được gửi.
        private static async Task<IResult> CancelStaffShiftAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.CancelAsync(id, currentUser, ct)).ToHttpResult();

        // Yêu cầu ghi nhận bắt đầu ca làm của nhân viên.
        private static async Task<IResult> StartStaffShiftAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.StartAsync(id, currentUser, ct)).ToHttpResult();

        // Yêu cầu ghi nhận hoàn tất ca làm của nhân viên.
        private static async Task<IResult> FinishStaffShiftAsync(
            [FromRoute] long id,
            ClaimsPrincipal currentUser,
            StaffShiftService service,
            CancellationToken ct)
            => (await service.FinishAsync(id, currentUser, ct)).ToHttpResult();
    }
}
