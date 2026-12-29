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
                .Produces<ServiceSessionGroupResponse>(StatusCodes.Status201Created).Produces<ServiceSessionGroupResponse>()
                .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            // OPS-22: quầy hỏi lại mỗi 15 giây.
            group.MapGet("/current", GetCurrentAsync).WithName("GetCurrentServiceSessionGroups").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<CurrentServiceSessionPage>().ProducesValidationProblem();
            // Đăng ký các thao tác trong vòng đời một phiên.
            group.MapGet("/{id:long}", GetServiceSessionByIdAsync).WithName("GetServiceSessionById").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<ServiceSessionResponse>().Produces(StatusCodes.Status404NotFound);
            // PATCH gộp điều phối phòng/giờ (lễ tân, quản lý) và bắt đầu/hoàn tất (nhân viên được phân công);
            // route mở cho mọi tài khoản nhân sự, service kiểm tra quyền theo từng nhóm trường.
            group.MapPatch("/{id:long}", UpdateServiceSessionAsync).WithName("UpdateServiceSession").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<ServiceSessionResponse>().ProducesValidationProblem()
                .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            // D-24: lịch đã check-in không hủy được dịch vụ; phiên chỉ dừng khi báo sự cố (quầy hoặc nhân viên được giao).
            group.MapPost("/{id:long}/incident", ReportIncidentAsync).WithName("ReportServiceSessionIncident").RequireAuthorization(AuthorizationPolicies.StaffOnly)
                .Produces<ServiceSessionResponse>().ProducesValidationProblem()
                .Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

            // Đăng ký phân công, thay người và thu hồi phân công.
            group.MapPost("/{id:long}/assignments", AssignStaffAsync).WithName("AssignStaffToSession").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<StaffAssignmentResponse>(StatusCodes.Status201Created).Produces<StaffAssignmentResponse>()
                .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            group.MapPatch("/{id:long}/assignments/{assignmentId:long}", ReassignStaffAsync).WithName("ReassignStaffOnSession").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<StaffAssignmentResponse>()
                .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);
            group.MapDelete("/{id:long}/assignments/{assignmentId:long}", RevokeAssignmentAsync).WithName("RevokeStaffAssignment").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

            // Đăng ký tuyến gửi nhắc việc cho nhân viên.
            group.MapPost("/{id:long}/notifications", SendAssignmentReminderAsync).WithName("SendAssignmentReminder").RequireAuthorization(AuthorizationPolicies.FrontDesk)
                .Produces<StaffNotificationResponse>(StatusCodes.Status201Created)
                .ProducesValidationProblem().Produces(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict);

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

        // Cập nhật một phần phiên: phòng/giờ dự kiến (OPS-06A) hoặc trạng thái (OPS-08).
        private static async Task<IResult> UpdateServiceSessionAsync(
            [FromRoute] long id,
            [FromBody] UpdateServiceSessionRequest req,
            ServiceSessionService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.PatchAsync(id, req, currentUser, ct)).ToHttpResult();

        // Báo sự cố khiến phiên không thể thực hiện, kèm lý do.
        private static async Task<IResult> ReportIncidentAsync(
            [FromRoute] long id, [FromBody] ReportIncidentRequest req, ServiceSessionService service,
            ClaimsPrincipal currentUser, CancellationToken ct)
            => (await service.ReportIncidentAsync(id, req, currentUser, ct)).ToHttpResult();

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

        // OPS-07C: Gửi nhắc việc thủ công.
        private static async Task<IResult> SendAssignmentReminderAsync(
            [FromRoute] long id,
            [FromBody] RemindAssignmentRequest req,
            StaffNotificationService service,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => (await service.SendReminderAsync(id, req, currentUser, ct)).ToHttpResult();
    }
}
