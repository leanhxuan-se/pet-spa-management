// Đăng ký các tuyến để nhân viên xem ca làm, phiên được giao và thông báo của mình.
// Định nghĩa các Minimal API endpoint cá nhân (/api/me) cho nhân viên đang đăng nhập.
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
    // Gom nhóm các endpoint /api/me dùng chung cho OPS-07C và OPS-11.
    internal static class MeEndpoint
    {
        // Đăng ký các route đọc dữ liệu cá nhân và đánh dấu thông báo đã đọc.
        public static IEndpointRouteBuilder MapMeEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/me").WithTags("Me");

            group.MapGet("/staff-shifts", GetMyStaffShiftsAsync).WithName("GetMyStaffShifts").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<IReadOnlyList<StaffShiftResponse>>().ProducesValidationProblem();
            group.MapGet("/service-sessions", GetMyServiceSessionsAsync).WithName("GetMyServiceSessions").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<IReadOnlyList<MyServiceSessionResponse>>().ProducesValidationProblem();
            // OPS-17/21: nhân viên hỏi lại mỗi 30 giây.
            group.MapGet("/notifications", GetMyNotificationsAsync).WithName("GetMyNotifications").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<MyNotificationListResponse>().ProducesValidationProblem();
            group.MapPatch("/notifications/{id:long}", UpdateNotificationAsync).WithName("UpdateMyNotification").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().Produces(StatusCodes.Status404NotFound);

            // Hồ sơ của chính nhân sự đăng nhập (mọi role nhân sự).
            group.MapGet("/profile", GetMyProfileAsync).WithName("GetMyProfile").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<StaffResponse>();
            group.MapPatch("/profile", UpdateMyProfileAsync).WithName("UpdateMyProfile").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .WithValidation<UpdateMyProfileRequest>()
                .Produces<StaffResponse>().Produces(StatusCodes.Status409Conflict);

            return app;
        }

        // Đọc hồ sơ của tôi.
        private static async Task<IResult> GetMyProfileAsync(StaffService service, ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.GetMyProfileAsync(currentUser, ct)).ToHttpResult();

        // Sửa một phần hồ sơ của tôi; không đổi được role, trạng thái, chức vụ.
        private static async Task<IResult> UpdateMyProfileAsync(
            [FromBody] UpdateMyProfileRequest request, StaffService service, ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.UpdateMyProfileAsync(request, currentUser, ct)).ToHttpResult();

        // Ca của tôi theo khoảng ngày giờ Việt Nam; mặc định 7 ngày trước đến 30 ngày sau hôm nay.
        private static async Task<IResult> GetMyStaffShiftsAsync(
            DateOnly? from,
            DateOnly? to,
            StaffShiftService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.GetMyStaffShiftsAsync(from, to, currentUser, ct)).ToHttpResult();

        // OPS-11: Lấy danh sách phiên dịch vụ có phân công còn hiệu lực của nhân viên đăng nhập.
        private static async Task<IResult> GetMyServiceSessionsAsync(
            DateOnly? from,
            DateOnly? to,
            ServiceSessionService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.GetMyAssignedSessionsAsync(from, to, currentUser, ct)).ToHttpResult();

        // OPS-07C & OPS-11: Lấy danh sách thông báo và số chưa đọc của nhân viên đăng nhập.
        private static async Task<IResult> GetMyNotificationsAsync(
            long? cursor,
            int? pageSize,
            StaffNotificationService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.GetMyNotificationsAsync(cursor, pageSize, currentUser, ct)).ToHttpResult();

        // OPS-07C: Cập nhật thông báo của nhân viên; body {"isRead": true} đánh dấu đã đọc.
        private static async Task<IResult> UpdateNotificationAsync(
            [FromRoute] long id,
            [FromBody] UpdateNotificationRequest request,
            StaffNotificationService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.UpdateAsync(id, request, currentUser, ct)).ToHttpResult();
    }
}
