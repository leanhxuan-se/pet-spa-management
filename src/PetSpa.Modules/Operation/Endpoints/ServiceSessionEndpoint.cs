// Đăng ký các tuyến HTTP và chính sách truy cập cho phiên dịch vụ.
// Định nghĩa các Minimal API endpoint cho phiên dịch vụ, phân công nhân viên và nhắc việc nội bộ.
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
    // Gom nhóm các endpoint /api/service-sessions của module Operation.
    internal static class ServiceSessionEndpoint
    {
        // Đăng ký các route phiên dịch vụ, phân công (OPS-07 -> OPS-07C) và bắt đầu thực hiện phiên (OPS-08).
        public static IEndpointRouteBuilder MapServiceSessionEndpoint(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/service-sessions").WithTags("ServiceSession");

            // Đăng ký tuyến bàn giao lịch hẹn và đọc nhóm phiên.
            group.MapPost("", CreateGroupAsync).WithName("CreateServiceSessionGroup").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<ServiceSessionGroupResponse>(StatusCodes.Status201Created).Produces<ServiceSessionGroupResponse>();
            // OPS-22: quầy hỏi lại mỗi 15 giây; ETag giúp trả 304 khi nhóm phiên không đổi.
            group.MapGet("/current", GetCurrentAsync).WithName("GetCurrentServiceSessionGroups").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<CurrentServiceSessionPage>().WithETag();
            // Đăng ký các thao tác trong vòng đời một phiên.
            group.MapGet("/{id:long}", GetServiceSessionByIdAsync).WithName("GetServiceSessionById").RequireAuthorization(AuthorizationPolicies.StaffOnly);
            group.MapPut("/{id:long}", UpdateServiceSessionAsync).WithName("UpdateServiceSession").RequireAuthorization(AuthorizationPolicies.FrontDesk);
            group.MapPost("/{id:long}/start", StartServiceSessionAsync).WithName("StartServiceSession").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<ServiceSessionResponse>();
            group.MapPost("/{id:long}/complete", CompleteServiceSessionAsync).WithName("CompleteServiceSession").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<ServiceSessionResponse>();
            group.MapDelete("/{id:long}", CancelServiceSessionAsync).WithName("CancelServiceSession").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces(StatusCodes.Status204NoContent);

            // Đăng ký phân công, thay người và thu hồi phân công.
            group.MapPost("/{id:long}/assignments", AssignStaffAsync).WithName("AssignStaffToSession").RequireAuthorization(AuthorizationPolicies.FrontDesk);
            group.MapPut("/{id:long}/assignments/{assignmentId:long}", ReassignStaffAsync).WithName("ReassignStaffOnSession").RequireAuthorization(AuthorizationPolicies.FrontDesk);
            group.MapDelete("/{id:long}/assignments/{assignmentId:long}", RevokeAssignmentAsync).WithName("RevokeStaffAssignment").RequireAuthorization(AuthorizationPolicies.FrontDesk);

            // Đăng ký tuyến gửi nhắc việc cho nhân viên.
            group.MapPost("/{id:long}/notifications", SendAssignmentReminderAsync).WithName("SendAssignmentReminder").RequireAuthorization(AuthorizationPolicies.StaffOnly);

            return app;
        }

        // Gửi kế hoạch phòng và khung giờ từng chi tiết để tạo nhóm phiên.
        private static async Task<IResult> CreateGroupAsync(
            [FromBody] CreateServiceSessionGroupRequest request, ServiceSessionGroupService service,
            ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.CreateAsync(request, currentUser, ct)).ToHttpResult();

        // Đọc nhóm phiên dịch vụ đang được theo dõi theo trang.
        private static async Task<IResult> GetCurrentAsync(
            [FromQuery] long? afterBookingId, [FromQuery] int? pageSize, ServiceSessionGroupService service,
            ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.GetCurrentAsync(afterBookingId, pageSize, currentUser, ct)).ToHttpResult();

        // OPS-07C: Xem chi tiết phiên dịch vụ (kiểm tra quyền lễ tân/quản lý hoặc nhân viên còn phân công hiệu lực).
        private static async Task<IResult> GetServiceSessionByIdAsync(
            [FromRoute] long id,
            ServiceSessionService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.GetByIdAsync(id, currentUser, ct)).ToHttpResult();

        // OPS-06A: Điều chỉnh phòng và khung giờ dự kiến cho phiên WAITING.
        private static async Task<IResult> UpdateServiceSessionAsync(
            [FromRoute] long id,
            [FromBody] UpdateServiceSessionRequest req,
            ServiceSessionService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.UpdateAsync(id, req, currentUser, ct)).ToHttpResult();

        // OPS-08: Nhân viên được phân công bắt đầu thực hiện phiên dịch vụ.
        private static async Task<IResult> StartServiceSessionAsync(
            [FromRoute] long id,
            ServiceSessionService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.StartAsync(id, currentUser, ct)).ToHttpResult();

        // Yêu cầu ghi nhận hoàn tất phiên dịch vụ.
        private static async Task<IResult> CompleteServiceSessionAsync(
            [FromRoute] long id, ServiceSessionService service, ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.CompleteAsync(id, currentUser, ct)).ToHttpResult();

        // Yêu cầu hủy phiên dịch vụ theo mã được gửi.
        private static async Task<IResult> CancelServiceSessionAsync(
            [FromRoute] long id, ServiceSessionService service, ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.CancelAsync(id, currentUser, ct)).ToHttpResult();

        // OPS-07: Phân công nhân viên và tự động gửi thông báo lần đầu.
        private static async Task<IResult> AssignStaffAsync(
            [FromRoute] long id,
            [FromBody] AssignStaffRequest req,
            StaffAssignmentService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.AssignAsync(id, req, currentUser, ct)).ToHttpResult();

        // OPS-07A: Đổi nhân viên phụ trách phân công và lưu lịch sử.
        private static async Task<IResult> ReassignStaffAsync(
            [FromRoute] long id,
            [FromRoute] long assignmentId,
            [FromBody] ReassignStaffRequest req,
            StaffAssignmentService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.ReassignAsync(id, assignmentId, req, currentUser, ct)).ToHttpResult();

        // OPS-07B: Hủy phân công mềm trên phiên WAITING.
        private static async Task<IResult> RevokeAssignmentAsync(
            [FromRoute] long id,
            [FromRoute] long assignmentId,
            StaffAssignmentService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.RevokeAsync(id, assignmentId, currentUser, ct)).ToHttpResult();

        // OPS-07C: Gửi nhắc việc thủ công kèm hỗ trợ header Idempotency-Key.
        private static async Task<IResult> SendAssignmentReminderAsync(
            [FromRoute] long id,
            [FromBody] RemindAssignmentRequest req,
            HttpRequest httpRequest,
            StaffNotificationService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            var idempotencyKey = httpRequest.Headers["Idempotency-Key"].FirstOrDefault();
            return (await service.SendReminderAsync(id, req, idempotencyKey, currentUser, ct)).ToHttpResult();
        }
    }
}
